using System.Net;
using System.Net.Mail;

namespace SistemasDenuncias.Services;

public class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IConfiguration configuration, ILogger<SmtpEmailSender> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task EnviarAsync(string destino, string asunto, string cuerpo)
    {
        var host = _configuration["Email:SmtpHost"];
        var puerto = int.TryParse(_configuration["Email:SmtpPort"], out var parsed) ? parsed : 587;
        var usuario = _configuration["Email:User"];
        var password = _configuration["Email:Password"];
        var remitente = _configuration["Email:Sender"] ?? usuario;
        var enableSsl = bool.TryParse(_configuration["Email:EnableSsl"], out var ssl) && ssl;

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(remitente))
            throw new InvalidOperationException("La configuración SMTP no está completa.");

        using var cliente = new SmtpClient(host, puerto)
        {
            EnableSsl = enableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

        if (!string.IsNullOrWhiteSpace(usuario))
            cliente.Credentials = new NetworkCredential(usuario, password);

        using var mensaje = new MailMessage(remitente, destino, asunto, cuerpo)
        {
            IsBodyHtml = false
        };

        try
        {
            await cliente.SendMailAsync(mensaje);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo enviar un correo de recuperación.");
            throw;
        }
    }
}
