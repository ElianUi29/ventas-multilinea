using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace VentasMultilinea.Api;

/// <summary>Regla de correo: obligatorio @gmail.com, parte local de 6 a 30 caracteres (letras, números y puntos).</summary>
public static class EmailPolicy
{
    private static readonly Regex Gmail = new(@"^(?=.{6,30}@)[a-z0-9]+(\.[a-z0-9]+)*@gmail\.com$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool TryNormalizar(string? entrada, out string email, out string clave)
    {
        email = clave = "";
        var e = (entrada ?? "").Trim().ToLowerInvariant();
        if (e.Length > 40 || !Gmail.IsMatch(e)) return false;
        email = e;
        clave = e[..e.IndexOf('@')].Replace(".", "") + "@gmail.com";   // Gmail ignora los puntos
        return true;
    }

    public static string? Normalizar(string entrada) => TryNormalizar(entrada, out _, out var c) ? c : null;
}

public static class CodigoVerificacion
{
    public static string Nuevo() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
    public static string Hash(string emailNormalizado, string codigo) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{emailNormalizado}:{codigo}")));
}

public class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string Usuario { get; set; } = "";
    public string Clave { get; set; } = "";
    public string Remitente { get; set; } = "";
    public bool EnableSsl { get; set; } = true;
}

public class EmailService(SmtpOptions o, ILogger<EmailService> log, IHostEnvironment env)
{
    public async Task EnviarCodigoAsync(string para, string nombre, string codigo)
    {
        if (string.IsNullOrWhiteSpace(o.Host))
        {
            if (!env.IsDevelopment()) throw new InvalidOperationException("SMTP no configurado.");
            // Solo en desarrollo: sin SMTP, el código se muestra en la consola de la API.
            log.LogWarning("SMTP no configurado (modo desarrollo). Código de verificación para {Email}: {Codigo}", para, codigo);
            return;
        }
        try
        {
            using var msg = new MailMessage(new MailAddress(o.Remitente, "Ventas Multilínea"), new MailAddress(para))
            {
                Subject = "Su código de verificación",
                Body = $"Hola {nombre},\n\nSu código de verificación es: {codigo}\nVence en 10 minutos.\n\nSi usted no creó esta cuenta, ignore este mensaje."
            };
            using var smtp = new SmtpClient(o.Host, o.Port) { EnableSsl = o.EnableSsl, Credentials = new NetworkCredential(o.Usuario, o.Clave) };
            await smtp.SendMailAsync(msg);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "No se pudo enviar el correo de verificación a {Email}", para);
            throw;
        }
    }
}
