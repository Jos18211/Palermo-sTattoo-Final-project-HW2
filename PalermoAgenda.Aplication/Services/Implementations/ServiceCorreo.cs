using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PalermoAgenda.Application.Config;
using PalermoAgenda.Application.Services.Interfaces;
using System.Net;
using System.Net.Mail;

namespace PalermoAgenda.Application.Services.Implementations
{
    public class ServiceCorreo : IServiceCorreo
    {
        private readonly IOptions<AppConfig> _options;
        private readonly ILogger<ServiceCorreo> _logger;

        public ServiceCorreo(IOptions<AppConfig> options, ILogger<ServiceCorreo> logger)
        {
            _options = options;
            _logger = logger;
        }

        public async Task<bool> EnviarAsync(string destinatario, string asunto, string cuerpoHtml,
                                            byte[]? adjunto = null, string? nombreAdjunto = null)
        {
            var smtp = _options.Value.SmtpConfiguration;

            // Validar que la configuración exista en appsettings
            if (smtp == null || string.IsNullOrEmpty(smtp.Server) || string.IsNullOrEmpty(smtp.UserName))
            {
                _logger.LogError("No se encuentra configurada la sección SmtpConfiguration en appsettings");
                return false;
            }

            try
            {
                // Dentro del try: un email con formato inválido lanza FormatException
                using var mensaje = new MailMessage(
                    new MailAddress(smtp.UserName, smtp.FromName),
                    new MailAddress(destinatario))
                {
                    Subject = asunto,
                    Body = cuerpoHtml,
                    IsBodyHtml = true
                };
                // El adjunto se libera junto con el mensaje (using var mensaje)
                if (adjunto != null)
                    mensaje.Attachments.Add(new Attachment(new MemoryStream(adjunto),
                        nombreAdjunto ?? "adjunto.pdf", "application/pdf"));

                // UseDefaultCredentials va ANTES de Credentials y en false:
                // asignarlo después reemplaza el usuario y la contraseña.
                using var cliente = new SmtpClient(smtp.Server, smtp.PortNumber)
                {
                    UseDefaultCredentials = false,
                    Credentials = new NetworkCredential(smtp.UserName, smtp.Password),
                    EnableSsl = smtp.EnableSsl
                };

                await cliente.SendMailAsync(mensaje);
                _logger.LogInformation("Correo enviado a {Destinatario}: {Asunto}", destinatario, asunto);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al enviar correo a {Destinatario}", destinatario);
                return false;
            }
        }
    }
}
