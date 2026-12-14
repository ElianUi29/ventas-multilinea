using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;

namespace VentasMultilinea.Api;

public static class AuthEndpoints
{
    private static readonly Regex NombreValido = new(@"^[a-zA-Z0-9._-]{3,30}$");
    private const int MinutosCodigo = 10, MaxIntentos = 5;

    private static object Sesion(UsuarioDb u, TokenService tokens)
    {
        var (token, expira) = tokens.Crear(u);
        return new { token, expira, usuario = new { u.Id, u.NombreUsuario, u.NombreCompleto, u.Rol } };
    }

    public static void MapAuth(this RouteGroupBuilder api)
    {
        // ---------- Registro (público): nombre + correo Gmail + contraseña ----------
        api.MapPost("/auth/registro", async (RegistroRequest r, IDbConnection db, EmailService mail) =>
        {
            var nombre = (r.Nombre ?? "").Trim();
            if (nombre.Length < 3 || nombre.Length > 120)
                return Results.BadRequest(new { error = "Ingrese su nombre (mínimo 3 caracteres)." });
            if (!EmailPolicy.TryNormalizar(r.Email, out var email, out var norm))
                return Results.BadRequest(new { error = "Use un correo Gmail válido, por ejemplo nombre@gmail.com." });
            if (!PasswordPolicy.Valida(r.Password, out var err))
                return Results.BadRequest(new { error = err });

            var existente = await db.QuerySingleOrDefaultAsync<ExistenteRow>(
                "SELECT Id, EmailVerificado FROM Usuario WHERE EmailNormalizado = @norm", new { norm });
            if (existente is { EmailVerificado: true })
                return Results.Conflict(new { error = "Este correo ya está registrado. Inicie sesión." });

            var codigo = CodigoVerificacion.Nuevo();
            var hashCodigo = CodigoVerificacion.Hash(norm, codigo);
            var hashClave = PasswordHasher.Hash(r.Password);   // la contraseña se guarda SOLO como hash

            try
            {
                if (existente is null)
                    await db.ExecuteAsync(@"
                        INSERT INTO Usuario(NombreUsuario, NombreCompleto, Email, EmailNormalizado, PasswordHash, Rol,
                                            EmailVerificado, CodigoHash, CodigoExpira, CodigoIntentos)
                        VALUES(@email, @nombre, @email, @norm, @hashClave, 'Vendedor', 0, @hashCodigo,
                               DATEADD(MINUTE, @min, SYSDATETIME()), 0)",
                        new { email, nombre, norm, hashClave, hashCodigo, min = MinutosCodigo });
                else
                    await db.ExecuteAsync(@"
                        UPDATE Usuario SET NombreCompleto = @nombre, PasswordHash = @hashClave, CodigoHash = @hashCodigo,
                                           CodigoExpira = DATEADD(MINUTE, @min, SYSDATETIME()), CodigoIntentos = 0
                        WHERE Id = @Id AND EmailVerificado = 0",
                        new { existente.Id, nombre, hashClave, hashCodigo, min = MinutosCodigo });
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return Results.Conflict(new { error = "Este correo ya está registrado. Inicie sesión." });
            }

            try { await mail.EnviarCodigoAsync(email, nombre, codigo); }
            catch { return Results.Json(new { error = "No se pudo enviar el correo de verificación. Intente más tarde." }, statusCode: 502); }

            return Results.Ok(new { requiereVerificacion = true, email });
        }).AllowAnonymous().RequireRateLimiting("registro");

        // ---------- Verificar el código enviado al correo (y entrar directo) ----------
        api.MapPost("/auth/verificar", async (VerificarRequest v, IDbConnection db, TokenService tokens) =>
        {
            const string invalido = "Código inválido o vencido.";
            if (!EmailPolicy.TryNormalizar(v.Email, out _, out var norm) || string.IsNullOrWhiteSpace(v.Codigo))
                return Results.BadRequest(new { error = invalido });

            var u = await db.QuerySingleOrDefaultAsync<UsuarioVerif>(@"
                SELECT Id, NombreUsuario, NombreCompleto, Rol, Activo, CodigoHash, CodigoIntentos,
                       CASE WHEN CodigoExpira > SYSDATETIME() THEN 1 ELSE 0 END AS Vigente
                FROM Usuario WHERE EmailNormalizado = @norm AND EmailVerificado = 0", new { norm });
            if (u is null || u.CodigoHash is null || !u.Activo) return Results.BadRequest(new { error = invalido });
            if (u.CodigoIntentos >= MaxIntentos)
                return Results.Json(new { error = "Demasiados intentos. Solicite un código nuevo." }, statusCode: 429);
            if (u.Vigente == 0) return Results.BadRequest(new { error = "El código venció. Solicite uno nuevo." });

            var enviado = CodigoVerificacion.Hash(norm, v.Codigo.Trim());
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(u.CodigoHash), Encoding.UTF8.GetBytes(enviado)))
            {
                await db.ExecuteAsync("UPDATE Usuario SET CodigoIntentos = CodigoIntentos + 1 WHERE Id = @Id", new { u.Id });
                return Results.BadRequest(new { error = invalido });
            }

            await db.ExecuteAsync(
                "UPDATE Usuario SET EmailVerificado = 1, CodigoHash = NULL, CodigoExpira = NULL, CodigoIntentos = 0 WHERE Id = @Id", new { u.Id });
            return Results.Ok(Sesion(new UsuarioDb { Id = u.Id, NombreUsuario = u.NombreUsuario, NombreCompleto = u.NombreCompleto, Rol = u.Rol }, tokens));
        }).AllowAnonymous().RequireRateLimiting("registro");

        // ---------- Reenviar código (siempre responde 204 para no revelar qué correos existen) ----------
        api.MapPost("/auth/reenviar-codigo", async (ReenviarRequest r, IDbConnection db, EmailService mail) =>
        {
            if (!EmailPolicy.TryNormalizar(r.Email, out var email, out var norm)) return Results.NoContent();
            var u = await db.QuerySingleOrDefaultAsync<UsuarioVerif>(
                "SELECT Id, NombreCompleto FROM Usuario WHERE EmailNormalizado = @norm AND EmailVerificado = 0 AND Activo = 1", new { norm });
            if (u is null) return Results.NoContent();

            var codigo = CodigoVerificacion.Nuevo();
            await db.ExecuteAsync(@"UPDATE Usuario SET CodigoHash = @ch, CodigoExpira = DATEADD(MINUTE, @min, SYSDATETIME()), CodigoIntentos = 0
                                    WHERE Id = @Id", new { ch = CodigoVerificacion.Hash(norm, codigo), min = MinutosCodigo, u.Id });
            try { await mail.EnviarCodigoAsync(email, u.NombreCompleto, codigo); }
            catch { return Results.Json(new { error = "No se pudo enviar el correo. Intente más tarde." }, statusCode: 502); }
            return Results.NoContent();
        }).AllowAnonymous().RequireRateLimiting("registro");

        // ---------- Login (público): correo o usuario + contraseña ----------
        api.MapPost("/auth/login", async (LoginRequest r, IDbConnection db, TokenService tokens) =>
        {
            if (string.IsNullOrWhiteSpace(r.Usuario) || string.IsNullOrEmpty(r.Password))
                return Results.BadRequest(new { error = "Ingrese su correo y contraseña." });

            var entrada = r.Usuario.Trim();
            var norm = EmailPolicy.Normalizar(entrada);
            var u = await db.QuerySingleOrDefaultAsync<UsuarioDb>(@"
                SELECT TOP 1 Id, NombreUsuario, NombreCompleto, Email, EmailVerificado, PasswordHash, Rol, Activo
                FROM Usuario
                WHERE NombreUsuario = @entrada OR (@norm IS NOT NULL AND EmailNormalizado = @norm)",
                new { entrada, norm });

            var ok = PasswordHasher.Verify(r.Password, u?.PasswordHash ?? PasswordHasher.Dummy);
            if (u is null || !ok || !u.Activo)
                return Results.Json(new { error = "Correo o contraseña incorrectos." }, statusCode: 401);
            if (!u.EmailVerificado)
                return Results.Json(new { error = "Debe verificar su correo antes de ingresar.", codigo = "email_no_verificado", email = u.Email }, statusCode: 403);

            return Results.Ok(Sesion(u, tokens));
        }).AllowAnonymous().RequireRateLimiting("login");

        // ---------- Sesión actual ----------
        api.MapGet("/auth/me", (ClaimsPrincipal u) => Results.Ok(new
        {
            id = int.Parse(u.FindFirstValue("sub")!),
            usuario = u.FindFirstValue("unique_name"),
            nombre = u.FindFirstValue("name"),
            rol = u.FindFirstValue("role")
        }));

        api.MapPost("/auth/cambiar-clave", async (CambioClave c, ClaimsPrincipal u, IDbConnection db) =>
        {
            if (!PasswordPolicy.Valida(c.Nueva, out var err)) return Results.BadRequest(new { error = err });
            var id = int.Parse(u.FindFirstValue("sub")!);
            var hash = await db.QuerySingleOrDefaultAsync<string>("SELECT PasswordHash FROM Usuario WHERE Id = @id AND Activo = 1", new { id });
            if (hash is null || !PasswordHasher.Verify(c.Actual ?? "", hash))
                return Results.BadRequest(new { error = "La contraseña actual es incorrecta." });
            await db.ExecuteAsync("UPDATE Usuario SET PasswordHash = @h WHERE Id = @id", new { h = PasswordHasher.Hash(c.Nueva), id });
            return Results.NoContent();
        });

        // ---------- Administración de usuarios (solo Admin) ----------
        var admin = api.MapGroup("/usuarios").RequireAuthorization(new AuthorizeAttribute { Roles = Roles.Admin });

        admin.MapGet("", async (IDbConnection db) =>
            Results.Ok(await db.QueryAsync<UsuarioDto>(
                "SELECT Id, NombreUsuario, NombreCompleto, Rol, Activo FROM Usuario ORDER BY NombreUsuario")));

        admin.MapPost("", async (NuevoUsuario n, IDbConnection db) =>
        {
            if (!NombreValido.IsMatch(n.NombreUsuario ?? ""))
                return Results.BadRequest(new { error = "Usuario: 3 a 30 caracteres (letras, números, punto, guion)." });
            if (string.IsNullOrWhiteSpace(n.NombreCompleto))
                return Results.BadRequest(new { error = "El nombre completo es obligatorio." });
            if (!Roles.Todos.Contains(n.Rol))
                return Results.BadRequest(new { error = "Rol inválido." });
            if (!PasswordPolicy.Valida(n.Password, out var err))
                return Results.BadRequest(new { error = err });
            try
            {
                var id = await db.ExecuteScalarAsync<int>(
                    @"INSERT INTO Usuario(NombreUsuario, NombreCompleto, PasswordHash, Rol)
                      OUTPUT INSERTED.Id VALUES(@NombreUsuario, @NombreCompleto, @h, @Rol)",
                    new { NombreUsuario = n.NombreUsuario.Trim(), NombreCompleto = n.NombreCompleto.Trim(), h = PasswordHasher.Hash(n.Password), n.Rol });
                return Results.Created($"/api/usuarios/{id}", new { id });
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return Results.Conflict(new { error = "Ya existe un usuario con ese nombre." });
            }
        });

        admin.MapPut("/{id:int}/estado", async (int id, EstadoUsuario e, ClaimsPrincipal u, IDbConnection db) =>
        {
            if (!e.Activo && id.ToString() == u.FindFirstValue("sub"))
                return Results.BadRequest(new { error = "No puede desactivar su propio usuario." });
            var n = await db.ExecuteAsync("UPDATE Usuario SET Activo = @Activo WHERE Id = @id", new { e.Activo, id });
            return n == 0 ? Results.NotFound() : Results.NoContent();
        });

        admin.MapPost("/{id:int}/reset-clave", async (int id, ResetClave r, IDbConnection db) =>
        {
            if (!PasswordPolicy.Valida(r.Password, out var err)) return Results.BadRequest(new { error = err });
            var n = await db.ExecuteAsync("UPDATE Usuario SET PasswordHash = @h WHERE Id = @id", new { h = PasswordHasher.Hash(r.Password), id });
            return n == 0 ? Results.NotFound() : Results.NoContent();
        });
    }
}
