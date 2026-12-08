using Microsoft.EntityFrameworkCore;
using PalermoAgenda.Infraestructure.Data;
using PalermoAgenda.Infraestructure.Models;
using PalermoAgenda.Infraestructure.Repository.Interfaces;

namespace PalermoAgenda.Infraestructure.Repository.Implementations
{
    // Datos para los gráficos de Reportes. idArtista = null: todo el negocio (administrador);
    // con valor: solo el artista del encargado.
    public class RepositoryReporte : IRepositoryReporte
    {
        private readonly PalermosTattooContext _context;
        private const int EstadoCancelada = 5;
        private const int EstadoNoAsistio = 6;

        public RepositoryReporte(PalermosTattooContext context)
        {
            _context = context;
        }

        // Reservas del período, sin las canceladas
        public async Task<ICollection<Cita>> ListCitasAsync(DateOnly desde, DateOnly hasta, int? idArtista)
        {
            return await _context.Set<Cita>()
                .Include(x => x.IdServicioNavigation)
                .Include(x => x.IdArtistaNavigation)
                .Where(x => x.Fecha >= desde && x.Fecha <= hasta
                         && x.IdEstadoCita != EstadoCancelada
                         && (idArtista == null || x.IdArtista == idArtista))
                .AsNoTracking()
                .ToListAsync();
        }

        // Líneas de producto de las facturas en firme del período (las proformas aún no son venta)
        public async Task<ICollection<FacturaDetalle>> ListVentasProductoAsync(DateTime desde, DateTime hasta, int? idArtista)
        {
            return await _context.Set<FacturaDetalle>()
                .Include(x => x.IdProductoNavigation)
                .Where(x => x.IdProducto != null
                         && x.IdFacturaNavigation.Estado == "Firme"
                         && x.IdFacturaNavigation.FechaFactura >= desde
                         && x.IdFacturaNavigation.FechaFactura < hasta.AddDays(1)
                         && (idArtista == null || x.IdFacturaNavigation.IdArtista == idArtista))
                .AsNoTracking()
                .ToListAsync();
        }
    
        // Facturas en firme del período (ingresos por mes y métodos de pago)
        public async Task<ICollection<Factura>> ListFacturasFirmeAsync(DateTime desde, DateTime hasta, int? idArtista)
        {
            return await _context.Set<Factura>()
                .Where(x => x.Estado == "Firme"
                         && x.FechaFactura >= desde
                         && x.FechaFactura < hasta.AddDays(1)
                         && (idArtista == null || x.IdArtista == idArtista))
                .AsNoTracking()
                .ToListAsync();
        }

        // Reservas que no se atendieron: canceladas y no asistidas
        public async Task<ICollection<Cita>> ListCitasPerdidasAsync(DateOnly desde, DateOnly hasta, int? idArtista)
        {
            return await _context.Set<Cita>()
                .Include(x => x.IdArtistaNavigation)
                .Where(x => x.Fecha >= desde && x.Fecha <= hasta
                         && (x.IdEstadoCita == EstadoCancelada || x.IdEstadoCita == EstadoNoAsistio)
                         && (idArtista == null || x.IdArtista == idArtista))
                .AsNoTracking()
                .ToListAsync();
        }
    }
}
