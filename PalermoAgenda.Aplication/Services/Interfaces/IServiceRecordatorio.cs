namespace PalermoAgenda.Application.Services.Interfaces
{
    public interface IServiceRecordatorio
    {
        Task<string> EnviarRecordatoriosAsync();
    }
}
