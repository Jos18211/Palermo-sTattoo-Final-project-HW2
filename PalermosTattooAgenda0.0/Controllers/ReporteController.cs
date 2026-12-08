using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PalermoAgenda.Application.Services.Interfaces;
using System.Security.Claims;

namespace PalermosTattooAgenda0.Web.Controllers
{
    // Gráficos (Chart.js) para el administrador (todo el negocio) y el encargado (solo su artista)
    [Authorize(Roles = "Administrador,Encargado")]
    public class ReporteController : Controller
    {
        private readonly IServiceReporte _serviceReporte;
        private readonly IServiceUsuario _serviceUsuario;

        private int IdUsuario => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        public ReporteController(IServiceReporte serviceReporte, IServiceUsuario serviceUsuario)
        {
            _serviceReporte = serviceReporte;
            _serviceUsuario = serviceUsuario;
        }

        // GET: Reporte?desde=2026-09-01&hasta=2026-12-31
        public async Task<IActionResult> Index(DateOnly? desde, DateOnly? hasta)
        {
            // Período por defecto: los últimos 3 meses y el próximo (incluye reservas futuras)
            var hoy = DateOnly.FromDateTime(DateTime.Today);
            var inicio = desde ?? hoy.AddMonths(-3);
            var fin = hasta ?? hoy.AddMonths(1);
            if (inicio > fin)
                (inicio, fin) = (fin, inicio);

            // El encargado solo ve los datos de su artista; el administrador, todos
            int? idArtista = null;
            if (User.IsInRole("Encargado"))
            {
                var encargado = await _serviceUsuario.FindByIdAsync(IdUsuario);
                idArtista = encargado.IdArtista ?? 0;
            }

            ViewBag.Desde = inicio;
            ViewBag.Hasta = fin;
            ViewBag.VentasPorProducto = await _serviceReporte.VentasPorProductoAsync(inicio, fin, idArtista);
            ViewBag.ReservasPorServicio = await _serviceReporte.ReservasPorServicioAsync(inicio, fin, idArtista);
            ViewBag.ReservasPorArtista = await _serviceReporte.ReservasPorArtistaAsync(inicio, fin, idArtista);
            ViewBag.ServiciosPorArtista = await _serviceReporte.ServiciosPorArtistaAsync(inicio, fin, idArtista);
            ViewBag.IngresosPorMes = await _serviceReporte.IngresosPorMesAsync(inicio, fin, idArtista);
            ViewBag.MetodosPago = await _serviceReporte.MetodosPagoAsync(inicio, fin, idArtista);
            ViewBag.PerdidasPorArtista = await _serviceReporte.PerdidasPorArtistaAsync(inicio, fin, idArtista);

            // Resumen del dashboard: el administrador ve el negocio de hoy y los más vendidos;
            // el encargado, las citas por estado de su artista
            if (User.IsInRole("Administrador"))
            {
                ViewBag.CitasHoy = await _serviceReporte.CitasHoyPorArtistaAsync();
                ViewBag.TopServicios = await _serviceReporte.TopServiciosAsync(3);
                ViewBag.TopProductos = await _serviceReporte.TopProductosAsync(3);
            }
            else
            {
                ViewBag.CitasPorEstado = await _serviceReporte.CitasPorEstadoAsync(idArtista);
            }
            return View();
        }
    }
}
