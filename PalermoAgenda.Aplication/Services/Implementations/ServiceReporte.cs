using PalermoAgenda.Application.DTOs;
using PalermoAgenda.Application.Services.Interfaces;
using PalermoAgenda.Infraestructure.Repository.Interfaces;
using System.Globalization;

namespace PalermoAgenda.Application.Services.Implementations
{
    // Agrupa los datos del repositorio (LINQ GroupBy) en el formato que dibuja Chart.js.
    // Los nombres de serie "Unidades", "Monto" y "Reservas" son llaves que la vista traduce.
    public class ServiceReporte : IServiceReporte
    {
        private readonly IRepositoryReporte _repository;
        private const int EstadoCancelada = 5;
        private const int EstadoNoAsistio = 6;

        public ServiceReporte(IRepositoryReporte repository)
        {
            _repository = repository;
        }

        // Unidades vendidas por producto (y su monto, para la tabla), de mayor a menor
        public async Task<GraficoDTO> VentasPorProductoAsync(DateOnly desde, DateOnly hasta, int? idArtista)
        {
            var detalles = await _repository.ListVentasProductoAsync(
                desde.ToDateTime(TimeOnly.MinValue), hasta.ToDateTime(TimeOnly.MinValue), idArtista);
            var grupos = detalles
                .GroupBy(d => d.IdProductoNavigation!.Nombre)
                .Select(g => new { Nombre = g.Key, Unidades = g.Sum(d => d.Cantidad), Monto = g.Sum(d => d.Subtotal) })
                .OrderByDescending(x => x.Unidades)
                .ToList();
            return new GraficoDTO
            {
                Etiquetas = grupos.Select(x => x.Nombre).ToList(),
                Series =
                {
                    new SerieGraficoDTO { Nombre = "Unidades", Valores = grupos.Select(x => (decimal)x.Unidades).ToList() },
                    new SerieGraficoDTO { Nombre = "Monto", Valores = grupos.Select(x => x.Monto).ToList() }
                }
            };
        }

        // Unidades vendidas de cada producto en todas las facturas en firme (IdProducto -> unidades).
        // La usa el catálogo para ordenar por los más vendidos.
        public async Task<Dictionary<int, int>> UnidadesVendidasPorProductoAsync()
        {
            var detalles = await _repository.ListVentasProductoAsync(new DateTime(2000, 1, 1), new DateTime(2100, 1, 1), null);
            return detalles
                .GroupBy(d => d.IdProducto!.Value)
                .ToDictionary(g => g.Key, g => g.Sum(d => d.Cantidad));
        }

        // ---------- Resumen del dashboard ----------

        // Citas de hoy por artista (sin canceladas); los artistas sin citas aparecen en 0
        public async Task<GraficoDTO> CitasHoyPorArtistaAsync()
        {
            var hoy = DateOnly.FromDateTime(DateTime.Today);
            var citas = await _repository.ListCitasAsync(hoy, hoy, null);
            var artistas = await _repository.ListArtistasActivosAsync();
            return new GraficoDTO
            {
                Etiquetas = artistas.Select(a => a.Nombre).ToList(),
                Series = { new SerieGraficoDTO { Nombre = "Reservas",
                    Valores = artistas.Select(a => (decimal)citas.Count(c => c.IdArtista == a.IdArtista)).ToList() } }
            };
        }

        // Los N servicios más vendidos en facturas en firme, en todos los artistas
        public async Task<GraficoDTO> TopServiciosAsync(int cantidad)
        {
            var detalles = await _repository.ListVentasServicioAsync();
            var top = detalles
                .GroupBy(d => d.IdServicioNavigation!.Nombre)
                .Select(g => new { Nombre = g.Key, Unidades = g.Sum(d => d.Cantidad) })
                .OrderByDescending(x => x.Unidades).ThenBy(x => x.Nombre)
                .Take(cantidad)
                .ToList();
            return new GraficoDTO
            {
                Etiquetas = top.Select(x => x.Nombre).ToList(),
                Series = { new SerieGraficoDTO { Nombre = "Unidades", Valores = top.Select(x => (decimal)x.Unidades).ToList() } }
            };
        }

        // Los N productos más vendidos (mismo cálculo que Ventas por producto, en todo el historial)
        public async Task<GraficoDTO> TopProductosAsync(int cantidad)
        {
            var todos = await VentasPorProductoAsync(new DateOnly(2000, 1, 1), new DateOnly(2100, 1, 1), null);
            return new GraficoDTO
            {
                Etiquetas = todos.Etiquetas.Take(cantidad).ToList(),
                Series = { new SerieGraficoDTO { Nombre = "Unidades", Valores = todos.Series[0].Valores.Take(cantidad).ToList() } }
            };
        }

        // Total de citas por estado (todas las fechas); cada barra con el color del estado
        public async Task<GraficoDTO> CitasPorEstadoAsync(int? idArtista)
        {
            var citas = await _repository.ListCitasConEstadoAsync(idArtista);
            var estados = await _repository.ListEstadosAsync();
            return new GraficoDTO
            {
                Etiquetas = estados.Select(e => e.Nombre).ToList(),
                Colores = estados.Select(e => e.Color).ToList(),
                Series = { new SerieGraficoDTO { Nombre = "Reservas",
                    Valores = estados.Select(e => (decimal)citas.Count(c => c.IdEstadoCita == e.IdEstadoCita)).ToList() } }
            };
        }

        public async Task<GraficoDTO> ReservasPorServicioAsync(DateOnly desde, DateOnly hasta, int? idArtista)
        {
            var citas = await _repository.ListCitasAsync(desde, hasta, idArtista);
            return Contar(citas.Select(c => c.IdServicioNavigation.Nombre));
        }

        public async Task<GraficoDTO> ReservasPorArtistaAsync(DateOnly desde, DateOnly hasta, int? idArtista)
        {
            var citas = await _repository.ListCitasAsync(desde, hasta, idArtista);
            return Contar(citas.Select(c => c.IdArtistaNavigation.Nombre));
        }

        // Una barra por artista, apilada con un color por servicio: qué servicios realiza cada uno
        public async Task<GraficoDTO> ServiciosPorArtistaAsync(DateOnly desde, DateOnly hasta, int? idArtista)
        {
            var citas = await _repository.ListCitasAsync(desde, hasta, idArtista);
            var artistas = citas.Select(c => c.IdArtistaNavigation.Nombre).Distinct().OrderBy(n => n).ToList();
            var servicios = citas.Select(c => c.IdServicioNavigation.Nombre).Distinct().OrderBy(n => n).ToList();
            var grafico = new GraficoDTO { Etiquetas = artistas };
            foreach (var servicio in servicios)
            {
                grafico.Series.Add(new SerieGraficoDTO
                {
                    Nombre = servicio,
                    Valores = artistas.Select(a => (decimal)citas.Count(c =>
                        c.IdArtistaNavigation.Nombre == a && c.IdServicioNavigation.Nombre == servicio)).ToList()
                });
            }
            return grafico;
        }

        // Total facturado en firme por mes. Se incluyen los meses sin ventas (en 0)
        // para que la línea no salte meses. El nombre del mes sale en el idioma activo.
        public async Task<GraficoDTO> IngresosPorMesAsync(DateOnly desde, DateOnly hasta, int? idArtista)
        {
            var facturas = await _repository.ListFacturasFirmeAsync(
                desde.ToDateTime(TimeOnly.MinValue), hasta.ToDateTime(TimeOnly.MinValue), idArtista);
            var grafico = new GraficoDTO();
            var serie = new SerieGraficoDTO { Nombre = "Ingresos" };
            for (var mes = new DateOnly(desde.Year, desde.Month, 1); mes <= hasta; mes = mes.AddMonths(1))
            {
                grafico.Etiquetas.Add(mes.ToString("MMM yyyy", CultureInfo.CurrentCulture));
                serie.Valores.Add(facturas.Where(f => f.FechaFactura.Year == mes.Year && f.FechaFactura.Month == mes.Month)
                                          .Sum(f => f.Total));
            }
            grafico.Series.Add(serie);
            return grafico;
        }

        // Cantidad de facturas por método de pago (las anteriores al script 04 no tienen método)
        public async Task<GraficoDTO> MetodosPagoAsync(DateOnly desde, DateOnly hasta, int? idArtista)
        {
            var facturas = await _repository.ListFacturasFirmeAsync(
                desde.ToDateTime(TimeOnly.MinValue), hasta.ToDateTime(TimeOnly.MinValue), idArtista);
            var grupos = facturas.GroupBy(f => string.IsNullOrEmpty(f.MetodoPago) ? "SinRegistrar" : f.MetodoPago)
                                 .Select(g => new { Metodo = g.Key, Cantidad = g.Count(), Monto = g.Sum(f => f.Total) })
                                 .OrderByDescending(x => x.Cantidad)
                                 .ToList();
            return new GraficoDTO
            {
                Etiquetas = grupos.Select(x => x.Metodo).ToList(),
                Series =
                {
                    new SerieGraficoDTO { Nombre = "Facturas", Valores = grupos.Select(x => (decimal)x.Cantidad).ToList() },
                    new SerieGraficoDTO { Nombre = "Monto", Valores = grupos.Select(x => x.Monto).ToList() }
                }
            };
        }

        // Canceladas y no asistidas por artista (dos series, barras agrupadas)
        public async Task<GraficoDTO> PerdidasPorArtistaAsync(DateOnly desde, DateOnly hasta, int? idArtista)
        {
            var citas = await _repository.ListCitasPerdidasAsync(desde, hasta, idArtista);
            var artistas = citas.Select(c => c.IdArtistaNavigation.Nombre).Distinct().OrderBy(n => n).ToList();
            return new GraficoDTO
            {
                Etiquetas = artistas,
                Series =
                {
                    new SerieGraficoDTO { Nombre = "Canceladas", Valores = artistas.Select(a => (decimal)citas.Count(c =>
                        c.IdArtistaNavigation.Nombre == a && c.IdEstadoCita == EstadoCancelada)).ToList() },
                    new SerieGraficoDTO { Nombre = "NoAsistio", Valores = artistas.Select(a => (decimal)citas.Count(c =>
                        c.IdArtistaNavigation.Nombre == a && c.IdEstadoCita == EstadoNoAsistio)).ToList() }
                }
            };
        }

        // Cantidad de reservas por nombre, de mayor a menor
        private static GraficoDTO Contar(IEnumerable<string> nombres)
        {
            var grupos = nombres.GroupBy(n => n)
                                .Select(g => new { Nombre = g.Key, Cantidad = g.Count() })
                                .OrderByDescending(x => x.Cantidad)
                                .ToList();
            return new GraficoDTO
            {
                Etiquetas = grupos.Select(x => x.Nombre).ToList(),
                Series = { new SerieGraficoDTO { Nombre = "Reservas", Valores = grupos.Select(x => (decimal)x.Cantidad).ToList() } }
            };
        }
    }
}
