using System.Net;
using System.Net.Mail;

namespace ReservasApi.Services;

public interface IEmailService
{
    Task EnviarCorreoVerificacionAsync(string correoDestino, string nombre, string codigo, string linkConfirmacion);

    /// <summary>
    /// RF-10: envía una notificación general. Devuelve false solo si el SMTP
    /// está configurado y el envío falla. Sin SMTP se muestra en consola.
    /// </summary>
    Task<bool> EnviarNotificacionAsync(string correoDestino, string nombre, string asunto, string detalle);
}

/// <summary>
/// Servicio de correo. En desarrollo escribe en consola el código y el enlace
/// para que puedas probar sin SMTP real. Si se configuran Smtp:* en appsettings
/// intenta enviar por SMTP.
/// </summary>
public class EmailService : IEmailService
{
    private readonly IConfiguration _cfg;
    private readonly ILogger<EmailService> _log;

    public EmailService(IConfiguration cfg, ILogger<EmailService> log)
    {
        _cfg = cfg;
        _log = log;
    }

    public async Task EnviarCorreoVerificacionAsync(string correoDestino, string nombre, string codigo, string linkConfirmacion)
    {
        var asunto = "Confirmación de cuenta - Reservas UES FMO";
        var cuerpo = $@"
Hola {nombre},

Gracias por registrarte en el sistema de Reservas UES FMO.

Tu código de verificación es: {codigo}

Ingrésalo en la pantalla «Confirmar cuenta» del sistema para activar tu cuenta
y crear tu contraseña. El código expira en 24 horas.

Si no solicitaste este registro, ignora este mensaje.
";

        var host = _cfg["Smtp:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            // Modo desarrollo / sin SMTP configurado: solo loguear
            _log.LogInformation(
                "=== CORREO DE VERIFICACIÓN (simulado) ===\nPara: {Correo}\nAsunto: {Asunto}\nCódigo: {Codigo}\nEnlace: {Link}\n========================================",
                correoDestino, asunto, codigo, linkConfirmacion);
            Console.WriteLine("=== CORREO DE VERIFICACIÓN (simulado) ===");
            Console.WriteLine($"Para: {correoDestino}");
            Console.WriteLine($"Código: {codigo}");
            Console.WriteLine($"Enlace: {linkConfirmacion}");
            Console.WriteLine("========================================");
            await Task.CompletedTask;
            return;
        }

        try
        {
            using var client = new SmtpClient(host, int.Parse(_cfg["Smtp:Port"] ?? "587"))
            {
                EnableSsl = bool.Parse(_cfg["Smtp:EnableSsl"] ?? "true"),
                Credentials = new NetworkCredential(_cfg["Smtp:User"], _cfg["Smtp:Password"])
            };
            using var msg = new MailMessage(
                _cfg["Smtp:From"] ?? "noreply@ues.edu.sv",
                correoDestino,
                asunto,
                cuerpo);
            await client.SendMailAsync(msg);
            _log.LogInformation("Correo de verificación enviado a {Correo}", correoDestino);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error al enviar correo a {Correo}. Se muestra el código en consola.", correoDestino);
            Console.WriteLine($"[FALLBACK] Código para {correoDestino}: {codigo} | Link: {linkConfirmacion}");
        }
    }

    public async Task<bool> EnviarNotificacionAsync(string correoDestino, string nombre, string asunto, string detalle)
    {
        var cuerpo = $"Hola {nombre},\n\n{asunto}\n\n{detalle}\n\nSistema de Reservas UES FMO";
        var host = _cfg["Smtp:Host"];

        if (string.IsNullOrWhiteSpace(host))
        {
            Console.WriteLine("=== NOTIFICACIÓN (sin SMTP: se registra en el sistema) ===");
            Console.WriteLine($"Para: {correoDestino}");
            Console.WriteLine($"Asunto: {asunto}");
            Console.WriteLine($"Detalle: {detalle}");
            Console.WriteLine("==========================================================");
            return true;
        }

        try
        {
            using var client = new SmtpClient(host, int.Parse(_cfg["Smtp:Port"] ?? "587"))
            {
                EnableSsl = bool.Parse(_cfg["Smtp:EnableSsl"] ?? "true"),
                Credentials = new NetworkCredential(_cfg["Smtp:User"], _cfg["Smtp:Password"])
            };
            using var msg = new MailMessage(
                _cfg["Smtp:From"] ?? "noreply@ues.edu.sv",
                correoDestino,
                asunto,
                cuerpo);
            await client.SendMailAsync(msg);
            return true;
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error al enviar notificación a {Correo}", correoDestino);
            return false;
        }
    }
}
