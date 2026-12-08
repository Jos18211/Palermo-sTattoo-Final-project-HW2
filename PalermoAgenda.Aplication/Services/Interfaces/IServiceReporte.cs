using PalermoAgenda.Application.DTOs;

namespace PalermoAgenda.Application.Services.Interfaces
{
    public interface IServiceReporte
    {
        Task<GraficoDTO> VentasPorProductoAsync(DateOnly desde, DateOnly hasta, int? idArtista);
        Task<GraficoDTO> ReservasPorServicioAsync(DateOnly desde, DateOnly hasta, int? idArtista);
        Task<GraficoDTO> ReservasPorArtistaAsync(DateOnly desde, DateOnly hasta, int? idArtista);
        Task<GraficoDTO> ServiciosPorArtistaAsync(DateOnly desde, DateOnly hasta, int? idArtista);
        Task<GraficoDTO> IngresosPorMesAsync(DateOnly desde, DateOnly hasta, int? idArtista);
        Task<GraficoDTO> MetodosPagoAsync(DateOnly desde, DateOnly hasta, int? idArtista);
        Task<GraficoDTO> PerdidasPorArtistaAsync(DateOnly desde, DateOnly hasta, int? idArtista);
        Task<Dictionary<int, int>> UnidadesVendidasPorProductoAsync();
        Task<GraficoDTO> CitasHoyPorArtistaAsync();
        Task<GraficoDTO> TopServiciosAsync(int cantidad);
        Task<GraficoDTO> TopProductosAsync(int cantidad);
        Task<GraficoDTO> CitasPorEstadoAsync(int? idArtista);
    }
}
