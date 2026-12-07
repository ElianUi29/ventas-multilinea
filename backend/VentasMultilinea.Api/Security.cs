using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;

namespace VentasMultilinea.Api;

/// <summary>Hash de contraseñas con PBKDF2-SHA256 y sal aleatoria. Nunca se guarda la clave en texto plano.</summary>
public static class PasswordHasher
{
    private const int Iteraciones = 210_000, TamSal = 16, TamHash = 32;
    // Se usa para gastar el mismo tiempo cuando el usuario no existe (evita revelar usuarios válidos).
    public static readonly string Dummy = Hash("clave-falsa-1");

    public static string Hash(string password)
    {
        var sal = RandomNumberGenerator.GetBytes(TamSal);
        var h = Rfc2898DeriveBytes.Pbkdf2(password, sal, Iteraciones, HashAlgorithmName.SHA256, TamHash);
        return $"v1.{Iteraciones}.{Convert.ToBase64String(sal)}.{Convert.ToBase64String(h)}";
    }

    public static bool Verify(string password, string guardado)
    {
        var p = guardado.Split('.');
        if (p.Length != 4 || p[0] != "v1" || !int.TryParse(p[1], out var iter)) return false;
        var sal = Convert.FromBase64String(p[2]);
        var esperado = Convert.FromBase64String(p[3]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, sal, iter, HashAlgorithmName.SHA256, esperado.Length);
        return CryptographicOperations.FixedTimeEquals(actual, esperado);
    }
}

public static class PasswordPolicy
{
    public static bool Valida(string? p, out string error)
    {
        error = "";
        if (string.IsNullOrEmpty(p) || p.Length < 8) error = "La contraseña debe tener al menos 8 caracteres.";
        else if (!p.Any(char.IsLetter) || !p.Any(char.IsDigit)) error = "La contraseña debe incluir letras y números.";
        return error == "";
    }

    public static string Generar()
    {
        const string alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        string p;
        do { p = new string(Enumerable.Range(0, 14).Select(_ => alfabeto[RandomNumberGenerator.GetInt32(alfabeto.Length)]).ToArray()); }
        while (!Valida(p, out _));
        return p;
    }
}

public class TokenService(JwtOptions opciones)
{
    public (string Token, DateTime Expira) Crear(UsuarioDb u)
    {
        var llave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opciones.Key));
        var expira = DateTime.UtcNow.AddMinutes(opciones.ExpiraMinutos);
        var claims = new[]
        {
            new Claim("sub", u.Id.ToString()),
            new Claim("unique_name", u.NombreUsuario),
            new Claim("name", u.NombreCompleto),
            new Claim("role", u.Rol)
        };
        var token = new JwtSecurityToken(opciones.Issuer, opciones.Audience, claims,
            expires: expira, signingCredentials: new SigningCredentials(llave, SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), expira);
    }
}

public static class Bootstrap
{
    /// <summary>Crea el usuario 'admin' la primera vez, si la tabla Usuario está vacía.</summary>
    public static async Task CrearAdminSiNoExisteAsync(string cs, ILogger log, string? claveConfigurada)
    {
        try
        {
            await using var db = new SqlConnection(cs);
            if (await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Usuario") > 0) return;

            var generada = string.IsNullOrWhiteSpace(claveConfigurada);
            var clave = generada ? PasswordPolicy.Generar() : claveConfigurada!;
            if (!PasswordPolicy.Valida(clave, out var err)) throw new InvalidOperationException("Seed:AdminPassword inválida. " + err);

            await db.ExecuteAsync(
                "INSERT INTO Usuario(NombreUsuario, NombreCompleto, PasswordHash, Rol) VALUES('admin', N'Administrador', @h, 'Admin')",
                new { h = PasswordHasher.Hash(clave) });

            if (generada) log.LogWarning("Usuario 'admin' creado. CONTRASEÑA INICIAL: {Clave}  (guárdela y cámbiela al ingresar)", clave);
            else log.LogWarning("Usuario 'admin' creado con la contraseña de Seed:AdminPassword.");
        }
        catch (SqlException ex)
        {
            log.LogError(ex, "No se pudo leer la tabla Usuario. ¿Ejecutó database/03_usuarios.sql?");
        }
    }
}
