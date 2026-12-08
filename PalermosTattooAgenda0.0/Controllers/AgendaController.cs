using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PalermoAgenda.Application.DTOs;
using PalermoAgenda.Application.Services.Interfaces;
using PalermosTattooAgenda0.Web.ViewModels;
using System.Security.Claims;

namespace PalermosTattooAgenda0.Web.Controllers
{
    // Agenda semanal por artista (sucursal): horario de atención, bloqueos y citas con el color de su estado.
    // El administrador escoge el artista; el encargado solo ve el suyo.
    [Authorize(Roles = "Administrador,Encargado")]
    public class AgendaController : Controller
    {
        private readonly IServiceCita _serviceCita;
        private readonly IServiceHorario _serviceHorario;
        private readonly IServiceBloqueo _serviceBloqueo;
        private readonly IServiceArtista _serviceArtista;
        private readonly IServiceUsuario _serviceUsuario;

        private int IdUsuario => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        public AgendaController(IServiceCita serviceCita, IServiceHorario serviceHorario, IServiceBloqueo serviceBloqueo,
                                IServiceArtista serviceArtista, IServiceUsuario serviceUsuario)
        {
            _serviceCita = serviceCita;
            _serviceHorario = serviceHorario;
            _serviceBloqueo = serviceBloqueo;
            _serviceArtista = serviceArtista;
            _serviceUsuario = serviceUsuario;
        }

        // GET: Agenda?idArtista=1&semana=2026-12-14
        public async Task<IActionResult> Index(int? idArtista, DateOnly? semana)
        {
            var artistas = await _serviceArtista.ListAsync();
            ICollection<CitaDTO> citas;

            if (User.IsInRole("Encargado"))
            {
                // El encargado no puede ver la agenda de otro artista
                var encargado = await _serviceUsuario.FindByIdAsync(IdUsuario);
                idArtista = encargado.IdArtista ?? 0;
                artistas = artistas.Where(a => a.IdArtista == idArtista).ToList();
                citas = await _serviceCita.ListByEncargadoAsync(IdUsuario);
            }
            else
            {
                idArtista ??= artistas.FirstOrDefault()?.IdArtista ?? 0;
                citas = await _serviceCita.ListAsync();
            }

            // La semana empieza el lunes; por defecto, la semana actual
            var dia = semana ?? DateOnly.FromDateTime(DateTime.Today);
            var lunes = dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));
            var domingo = lunes.AddDays(6);

            var vm = new ViewModelAgenda
            {
                IdArtista = idArtista.Value,
                Lunes = lunes,
                Artistas = new SelectList(artistas, nameof(ArtistaDTO.IdArtista), nameof(ArtistaDTO.Nombre), idArtista),
                NombreArtista = artistas.FirstOrDefault(a => a.IdArtista == idArtista)?.Nombre ?? "",
                Horarios = (await _serviceHorario.ListByArtistaAsync(idArtista.Value))
                            .Where(h => h.Fecha >= lunes && h.Fecha <= domingo).ToList(),
                Bloqueos = (await _serviceBloqueo.ListByArtistaAsync(idArtista.Value))
                            .Where(b => b.Fecha >= lunes && b.Fecha <= domingo).ToList(),
                Citas = citas.Where(c => c.IdArtista == idArtista && c.Fecha >= lunes && c.Fecha <= domingo)
                             .OrderBy(c => c.Fecha).ThenBy(c => c.HoraInicio).ToList(),
                Estados = await _serviceCita.ListEstadosAsync()
            };

            // Rango de horas que se dibuja: de 8:00 a 20:00, ampliado si algún horario o cita se sale
            var inicios = vm.Horarios.Select(h => h.HoraInicio).Concat(vm.Citas.Select(c => c.HoraInicio));
            var fines = vm.Horarios.Select(h => h.HoraFin).Concat(vm.Citas.Select(c => c.HoraFin));
            vm.HoraDesde = Math.Min(8, inicios.Any() ? inicios.Min().Hour : 8);
            vm.HoraHasta = Math.Max(20, fines.Any() ? (fines.Max().Minute > 0 ? fines.Max().Hour + 1 : fines.Max().Hour) : 20);
            return View(vm);
        }
    }
}
