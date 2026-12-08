using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using PalermoAgenda.Application.DTOs;
using PalermoAgenda.Application.Services.Implementations;
using PalermoAgenda.Application.Services.Interfaces;
using PalermosTattooAgenda0.Web.Resources;
using PalermosTattooAgenda0.Web.Util;
using System.Security.Claims;

namespace PalermosTattooAgenda0.Web.Controllers
{
    // Cualquier usuario con sesión: el cliente ve sus reservas, el encargado las de su artista
    // y el administrador todas. Registrar queda solo para el encargado (ver Create).
    [Authorize]
    public class CitaController : Controller
    {
        private readonly IServiceCita _serviceCita;
        private readonly IServiceUsuario _serviceUsuario;
        private readonly IServiceArtista _serviceArtista;
        private readonly IServiceServicio _serviceServicio;
        private readonly IServiceHorario _serviceHorario;
        private readonly IServiceBloqueo _serviceBloqueo;
        private readonly IServiceTokenCita _serviceToken;
        private readonly IStringLocalizer<TextosCita> _textos;

        // El encargado es el usuario que inició sesión (claim guardado en LoginController)
        private int IdEncargado => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        // Mismo claim; con este nombre se lee mejor cuando quien consulta es el cliente
        private int IdUsuario => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        public CitaController(IServiceCita serviceCita, IServiceUsuario serviceUsuario,
                              IServiceArtista serviceArtista, IServiceServicio serviceServicio,
                              IServiceHorario serviceHorario, IServiceBloqueo serviceBloqueo, IServiceTokenCita serviceToken,
            IStringLocalizer<TextosCita> textos)
        {
            _serviceCita = serviceCita;
            _serviceUsuario = serviceUsuario;
            _serviceArtista = serviceArtista;
            _serviceServicio = serviceServicio;
            _serviceHorario = serviceHorario;
            _serviceBloqueo = serviceBloqueo;
            _serviceToken = serviceToken;
            _textos = textos;
        }   
        public async Task<ActionResult> Index()
        {
            if (TempData.ContainsKey("Mensaje"))
                ViewBag.NotificationMessage = TempData["Mensaje"];
            ICollection<CitaDTO> collection;
            if (User.IsInRole("Administrador"))
                collection = await _serviceCita.ListAsync();                     // todas
            else if (User.IsInRole("Encargado"))
                collection = await _serviceCita.ListByEncargadoAsync(IdEncargado); // las de su artista
            else
                collection = await _serviceCita.ListByClienteAsync(IdUsuario);     // solo las suyas
            return View(collection);
        }
        public async Task<IActionResult> Details(int? id)
        {
            try
            {
                if (id == null)
                {
                    return RedirectToAction("Index");
                }
                CitaDTO? @object;
                if (User.IsInRole("Administrador"))
                    @object = await _serviceCita.FindDetalleAsync(id.Value);
                else if (User.IsInRole("Encargado"))
                    @object = await _serviceCita.FindByIdAsync(id.Value, IdEncargado);
                else
                {
                    // El cliente solo puede abrir sus propias citas (también escribiendo la URL)
                    @object = await _serviceCita.FindDetalleAsync(id.Value);
                    if (@object != null && @object.IdCliente != IdUsuario)
                        @object = null;
                }
                if (@object == null)
                {
                    throw new Exception(_textos["NoExiste"].Value);
                }
                return View(@object);
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }
        }

        // Datos que el formulario muestra pero no se editan: sucursal, servicios, horarios y bloqueos
        private async Task CargarDatos(CitaDTO dto)
        {
            var sucursal = await _serviceArtista.FindByIdAsync(dto.IdArtista);
            ViewBag.NombreSucursal = sucursal?.Nombre;
            ViewBag.Servicios = await _serviceServicio.ListByArtistaAsync(dto.IdArtista);
            var hoy = DateOnly.FromDateTime(DateTime.Today);
            ViewBag.Horarios = (await _serviceHorario.ListByArtistaAsync(dto.IdArtista))
                                .Where(h => h.Fecha >= hoy).OrderBy(h => h.Fecha).ThenBy(h => h.HoraInicio).ToList();
            ViewBag.Bloqueos = (await _serviceBloqueo.ListByArtistaAsync(dto.IdArtista))
                                .Where(b => b.Fecha >= hoy).OrderBy(b => b.Fecha).ToList();
            // Si ya se había escogido un cliente (al volver con errores), se vuelve a mostrar
            if (dto.IdCliente > 0)
            {
                var cliente = await _serviceUsuario.FindByIdAsync(dto.IdCliente);
                ViewBag.ClienteNombre = cliente?.Nombre;
                ViewBag.ClienteEmail = cliente?.Email;
            }
        }

        // GET: Cita/Create
        [Authorize(Roles = "Encargado")]
        public async Task<IActionResult> Create()
        {
            // La sucursal es la del encargado, no se selecciona
            var encargado = await _serviceUsuario.FindByIdAsync(IdEncargado);
            var dto = new CitaDTO
            {
                IdArtista = encargado.IdArtista ?? 0,
                Fecha = DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
                HoraInicio = new TimeOnly(10, 0)
            };
            await CargarDatos(dto);
            return View(dto);
        }

        [Authorize(Roles = "Encargado")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CitaDTO dto)
        {
            // La sucursal siempre es la del encargado, no la que venga del formulario
            var encargado = await _serviceUsuario.FindByIdAsync(IdEncargado);
            dto.IdArtista = encargado.IdArtista ?? 0;

            // IdCliente exist? (si viene en 0 ya lo valida el [Range] del DTO)
            if (dto.IdCliente > 0 && await _serviceUsuario.FindByIdAsync(dto.IdCliente) == null)
                ModelState.AddModelError(string.Empty, _textos["ClienteNoExiste"].Value);

            // Reglas de negocio: horario, bloqueos y sobreposición (capa de servicio)
            if (ModelState.IsValid)
            {
                var error = await _serviceCita.ValidarAsync(dto);
                if (error != null) ModelState.AddModelError(string.Empty, error);
            }

            // El formulario se envía por AJAX: los errores vuelven como BadRequest
            // y la vista los muestra con SweetAlert sin recargar la página
            if (!ModelState.IsValid)
            {
                string errors = string.Join("; ", ModelState.Values
                                   .SelectMany(x => x.Errors)
                                   .Select(x => x.ErrorMessage));
                return BadRequest(errors);
            }

            var idCita = await _serviceCita.AddAsync(dto);
            return Json(new { mensaje = _textos["Registrada", idCita].Value });
        }

        // GET: Cita/Confirmar?token=... (enlace del correo: solo muestra el detalle)
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Confirmar(string? token)
        {
            var id = _serviceToken.Leer(token);
            var cita = id == null ? null : await _serviceCita.FindDetalleAsync(id.Value);
            ViewBag.Token = token;
            return View(cita);
        }

        // POST: registra la confirmación
        [HttpPost, ActionName("Confirmar")]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public async Task<IActionResult> ConfirmarPost(string? token)
        {
            var id = _serviceToken.Leer(token);
            if (id != null)
            {
                var error = await _serviceCita.ConfirmarAsync(id.Value);
                TempData["Confirmacion"] = error ?? _textos["Confirmada"].Value;
            }
            return RedirectToAction("Confirmar", new { token });
        }
    }
}
