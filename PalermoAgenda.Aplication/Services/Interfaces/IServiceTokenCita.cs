namespace PalermoAgenda.Application.Services.Interfaces
{
    public interface IServiceTokenCita
    {
        string Generar(int idCita);
        int? Leer(string? token);
    }
}
