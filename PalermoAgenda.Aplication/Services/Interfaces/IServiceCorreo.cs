using PalermoAgenda.Application.Services.Interfaces;

namespace PalermoAgenda.Application.Services.Interfaces
{
    public interface IServiceCorreo
    {
        // adjunto opcional (por ejemplo, el PDF de la factura)
        Task<bool> EnviarAsync(string destinatario, string asunto, string cuerpoHtml,
                               byte[]? adjunto = null, string? nombreAdjunto = null);
    }
}
