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

    public static void MapAuth(this RouteGroupBuilder api)
    {
        // ---------- Login (público, con límite de 5 intentos por minuto por IP) ----------
        api.MapPost("/auth/login", async (LoginRequest r, IDbConnection db, TokenService tokens) =>
        {
            if (string.IsNullOrWhiteSpace(r.Usuario) || string.IsNullOrEmpty(r.Password))
                return Results.BadRequest(new { error = "Usuario y contraseña son obligatorios." });

            var u = await db.QuerySingleOrDefaultAsync<UsuarioDb>(
                "SELECT Id, NombreUsuario, NombreCompleto, PasswordHash, Rol, Activo FROM Usuario WHERE NombreUsuario = @Usuario",
                new { Usuario = r.Usuario.Trim() });

            var ok = PasswordHasher.Verify(r.Password, u?.PasswordHash ?? PasswordHasher.Dummy);
            if (u is null || !ok || !u.Activo)
                return Results.Json(new { error = "Usuario o contraseña incorrectos." }, statusCode: 401);

            var (token, expira) = tokens.Crear(u);
            return Results.Ok(new
            {
                token,
                expira,
                usuario = new { u.Id, u.NombreUsuario, u.NombreCompleto, u.Rol }
            });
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
