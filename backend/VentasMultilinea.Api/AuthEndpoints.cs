using System.Data;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;

namespace VentasMultilinea.Api;

public static class AuthEndpoints
{
    private static readonly Regex NombreValido = new(@"^[a-zA-Z0-9._-]{3,30}$");

    private static object Sesion(UsuarioDb u, TokenService tokens)
    {
        var (token, expira) = tokens.Crear(u);
        return new { token, expira, usuario = new { u.Id, u.NombreUsuario, u.NombreCompleto, u.Rol } };
    }

    public static void MapAuth(this RouteGroupBuilder api)
    {
        // ---------- Registro directo (público, sin verificación de correo) ----------
        api.MapPost("/auth/registro", async (RegistroRequest r, IDbConnection db, TokenService tokens) =>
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
            if (existente is not null)
                return Results.Conflict(new { error = "Este correo ya está registrado. Inicie sesión." });

            var hashClave = PasswordHasher.Hash(r.Password);

            try
            {
                var nuevoId = await db.ExecuteScalarAsync<int>(@"
                    INSERT INTO Usuario(NombreUsuario, NombreCompleto, Email, EmailNormalizado, PasswordHash, Rol,
                                        Activo, EmailVerificado, CodigoHash, CodigoExpira, CodigoIntentos)
                    OUTPUT INSERTED.Id
                    VALUES(@email, @nombre, @email, @norm, @hashClave, 'Vendedor', 1, 1, NULL, NULL, 0)",
                    new { email, nombre, norm, hashClave });

                return Results.Ok(Sesion(new UsuarioDb
                {
                    Id = nuevoId,
                    NombreUsuario = email,
                    NombreCompleto = nombre,
                    Rol = "Vendedor"
                }, tokens));
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return Results.Conflict(new { error = "Este correo ya está registrado. Inicie sesión." });
            }
        }).AllowAnonymous().RequireRateLimiting("registro");

        // ---------- Login (público): correo o usuario + contraseña (sin bloqueo por verificación) ----------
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
                    @"INSERT INTO Usuario(NombreUsuario, NombreCompleto, PasswordHash, Rol, Activo, EmailVerificado)
                      OUTPUT INSERTED.Id VALUES(@NombreUsuario, @NombreCompleto, @h, @Rol, 1, 1)",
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