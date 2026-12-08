using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Mvc.Rendering;
using PalermoAgenda.Application.DTOs;
using PalermoAgenda.Application.Services.Interfaces;
using PalermosTattooAgenda0.Web.Util;
using PalermosTattooAgenda0.Web.Resources;
using System.Security.Claims;

namespace PalermosTattooAgenda0.Web.Controllers
{
    // Mantenimiento de Horarios y Bloqueos por sucursal
    [Authorize(Roles = "Administrador,Encargado")]
    public class HorarioController : Controller
    {
        private readonly IServiceHorario _serviceHorario;
        private readonly IServiceBloqueo _serviceBloqueo;
        private readonly IServiceArtista _serviceArtista;
        private readonly IServiceUsuario _serviceUsuario;
        private readonly IStringLocalizer<TextosHorario> _textos;

        public HorarioController(IServiceHorario serviceHorario,
                                 IServiceBloqueo serviceBloqueo,
                                 IServiceArtista serviceArtista,
                                 IServiceUsuario serviceUsuario,
            IStringLocalizer<TextosHorario> textos)
        {
            _serviceHorario = serviceHorario;
            _serviceBloqueo = serviceBloqueo;
            _serviceArtista = serviceArtista;
            _serviceUsuario = serviceUsuario;
            _textos = textos;
        }

        // El encargado solo gestiona su artista; el administrador, todos (null)
        private async Task<int?> ArtistaDelEncargado()
        {
            if (!User.IsInRole("Encargado")) return null;
            var encargado = await _serviceUsuario.FindByIdAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));
            return encargado.IdArtista ?? 0;
        }

        private async Task CargarSucursales(int? seleccionada)
        {
            var sucursales = await _serviceArtista.ListAsync();
            var propio = await ArtistaDelEncargado();
            if (propio.HasValue)
                sucursales = sucursales.Where(a => a.IdArtista == propio.Value).ToList();
            ViewBag.ListSucursales = new SelectList(sucursales,
                nameof(ArtistaDTO.IdArtista), nameof(ArtistaDTO.Nombre), seleccionada);
        }

        // GET: Horario?idArtista=1  -> horarios y bloqueos de la sucursal seleccionada
        public async Task<IActionResult> Index(int? idArtista)
        {
            if (TempData.ContainsKey("Mensaje"))
                ViewBag.NotificationMessage = TempData["Mensaje"];

            idArtista = await ArtistaDelEncargado() ?? idArtista;
            await CargarSucursales(idArtista);
            ViewBag.IdArtista = idArtista;
            ViewBag.Horarios = new List<HorarioDTO>();
            ViewBag.Bloqueos = new List<BloqueoDTO>();

            if (idArtista.HasValue)
            {
                ViewBag.Horarios = await _serviceHorario.ListByArtistaAsync(idArtista.Value);
                ViewBag.Bloqueos = await _serviceBloqueo.ListByArtistaAsync(idArtista.Value);
            }
            return View();
        }

        // GET: Horario/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var dto = await _serviceHorario.FindByIdAsync(id);
            var propio = await ArtistaDelEncargado();
            if (dto == null || (propio.HasValue && dto.IdArtista != propio.Value)) return RedirectToAction(nameof(Index));
            return View(dto);
        }

        // GET: Horario/DetailsBloqueo/5
        public async Task<IActionResult> DetailsBloqueo(int id)
        {
            var dto = await _serviceBloqueo.FindByIdAsync(id);
            var propio = await ArtistaDelEncargado();
            if (dto == null || (propio.HasValue && dto.IdArtista != propio.Value)) return RedirectToAction(nameof(Index));
            return View(dto);
        }

        // GET: Horario/Create?idArtista=1
        public async Task<IActionResult> Create(int? idArtista)
        {
            idArtista = await ArtistaDelEncargado() ?? idArtista;
            await CargarSucursales(idArtista);
            return View(new HorarioDTO
            {
                IdArtista = idArtista ?? 0,
                Fecha = DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
                HoraInicio = new TimeOnly(9, 0),
                HoraFin = new TimeOnly(17, 0)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(HorarioDTO dto)
        {
            // El encargado no puede registrar horarios de otro artista
            dto.IdArtista = await ArtistaDelEncargado() ?? dto.IdArtista;
            // Reglas de negocio: fecha vigente y sobreposiciones (capa de servicio)
            if (ModelState.IsValid)
            {
                var error = await _serviceHorario.ValidarAsync(dto);
                if (error != null) ModelState.AddModelError(string.Empty, error);
            }

            if (!ModelState.IsValid)
            {
                string errors = string.Join("; ", ModelState.Values
                                   .SelectMany(x => x.Errors)
                                   .Select(x => x.ErrorMessage));
                ViewBag.NotificationMessage = SweetAlertHelper.Mensaje(_textos["Horario"].Value, errors, SweetAlertMessageType.error);
                await CargarSucursales(dto.IdArtista);
                return View(dto);
            }

            await _serviceHorario.AddAsync(dto);
            TempData["Mensaje"] = SweetAlertHelper.Mensaje(_textos["CrearHorario"].Value, _textos["HorarioRegistrado"].Value, SweetAlertMessageType.success);
            return RedirectToAction(nameof(Index), new { idArtista = dto.IdArtista });
        }

        // GET: Horario/CreateBloqueo?idArtista=1
        public async Task<IActionResult> CreateBloqueo(int? idArtista)
        {
            idArtista = await ArtistaDelEncargado() ?? idArtista;
            await CargarSucursales(idArtista);
            return View(new BloqueoDTO
            {
                IdArtista = idArtista ?? 0,
                Fecha = DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
                HoraInicio = new TimeOnly(12, 0),
                HoraFin = new TimeOnly(13, 0)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBloqueo(BloqueoDTO dto)
        {
            dto.IdArtista = await ArtistaDelEncargado() ?? dto.IdArtista;
            if (ModelState.IsValid)
            {
                var error = await _serviceBloqueo.ValidarAsync(dto);
                if (error != null) ModelState.AddModelError(string.Empty, error);
            }

            if (!ModelState.IsValid)
            {
                string errors = string.Join("; ", ModelState.Values
                                   .SelectMany(x => x.Errors)
                                   .Select(x => x.ErrorMessage));
                ViewBag.NotificationMessage = SweetAlertHelper.Mensaje(_textos["Bloqueo"].Value, errors, SweetAlertMessageType.error);
                await CargarSucursales(dto.IdArtista);
                return View(dto);
            }

            await _serviceBloqueo.AddAsync(dto);
            TempData["Mensaje"] = SweetAlertHelper.Mensaje(_textos["CrearBloqueo"].Value, _textos["BloqueoRegistrado"].Value, SweetAlertMessageType.success);
            return RedirectToAction(nameof(Index), new { idArtista = dto.IdArtista });
        }
    }
}
