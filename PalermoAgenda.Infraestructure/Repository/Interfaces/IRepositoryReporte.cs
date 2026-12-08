using PalermoAgenda.Infraestructure.Models;

namespace PalermoAgenda.Infraestructure.Repository.Interfaces
{
    public interface IRepositoryReporte
    {
        Task<ICollection<Cita>> ListCitasAsync(DateOnly desde, DateOnly hasta, int? idArtista);
        Task<ICollection<FacturaDetalle>> ListVentasProductoAsync(DateTime desde, DateTime hasta, int? idArtista);
        Task<ICollection<Factura>> ListFacturasFirmeAsync(DateTime desde, DateTime hasta, int? idArtista);
        Task<ICollection<Cita>> ListCitasPerdidasAsync(DateOnly desde, DateOnly hasta, int? idArtista);
        Task<ICollection<Artista>> ListArtistasActivosAsync();
        Task<ICollection<FacturaDetalle>> ListVentasServicioAsync();
        Task<ICollection<Cita>> ListCitasConEstadoAsync(int? idArtista);
        Task<ICollection<EstadoCita>> ListEstadosAsync();
    }
}
