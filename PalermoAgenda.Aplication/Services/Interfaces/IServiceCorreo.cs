using PalermoAgenda.Application.Services.Interfaces;

namespace PalermoAgenda.Application.Services.Interfaces
{
    public interface IServiceCorreo
    {
        Task<bool> EnviarAsync(string destinatario, string asunto, string cuerpoHtml);
    }
}
