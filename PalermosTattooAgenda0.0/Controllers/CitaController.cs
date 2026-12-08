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
            ViewBag.Estados = await _serviceCita.ListEstadosAsync();             // filtro por estado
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
                if (TempData.ContainsKey("Mensaje"))
                    ViewBag.NotificationMessage = TempData["Mensaje"];
                await CargarAcciones(@object);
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

        /*********************************************************************/
        // Reserva hecha por el CLIENTE: escoge servicio, artista, fecha y una
        // hora disponible. Usa las mismas reglas (ValidarAsync) y el mismo
        // registro (AddAsync, que crea la proforma) que la reserva del encargado.
        /*********************************************************************/

        // GET: Cita/Reservar?idServicio=5
        [Authorize(Roles = "Cliente")]
        public async Task<IActionResult> Reservar(int? idServicio)
        {
            ViewBag.Servicios = await _serviceServicio.ListAsync();
            var dto = new CitaDTO
            {
                IdServicio = idServicio ?? 0,
                Fecha = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
            };
            return View(dto);
        }

        // GET: Cita/ArtistasDelServicio?idServicio=5 -> artistas activos que realizan el servicio
        [Authorize(Roles = "Cliente")]
        public async Task<IActionResult> ArtistasDelServicio(int idServicio)
        {
            var servicio = await _serviceServicio.FindByIdAsync(idServicio);
            if (servicio == null || !servicio.Estado)
                return Json(Array.Empty<object>());
            return Json(servicio.IdArtista
                .Where(a => a.Estado)
                .OrderBy(a => a.Nombre)
                .Select(a => new { a.IdArtista, a.Nombre }));
        }

        // GET: Cita/HorasDisponibles?idArtista=1&idServicio=5&fecha=2026-12-10
        // Lo usan la reserva del cliente y Reprogramar (idCita: su propio espacio cuenta como libre)
        public async Task<IActionResult> HorasDisponibles(int idArtista, int idServicio, DateOnly fecha, int idCita = 0)
        {
            var horas = await _serviceCita.HorasDisponiblesAsync(idArtista, idServicio, fecha, idCita);
            return Json(horas.Select(h => h.ToString("HH:mm")));
        }

        // POST: Cita/Reservar (AJAX, igual que Create)
        [Authorize(Roles = "Cliente")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reservar(CitaDTO dto)
        {
            // El cliente siempre es quien inició sesión: nunca viene del formulario
            dto.IdCliente = IdUsuario;
            ModelState.Remove(nameof(dto.IdCliente));
            // Sin hora escogida: mensaje claro en lugar del error de conversión
            if (string.IsNullOrEmpty(Request.Form["HoraInicio"]))
            {
                ModelState.Remove(nameof(dto.HoraInicio));
                ModelState.AddModelError(string.Empty, _textos["SeleccioneHora"].Value);
            }

            if (ModelState.IsValid)
            {
                var error = await _serviceCita.ValidarAsync(dto);
                if (error != null) ModelState.AddModelError(string.Empty, error);
            }
            if (!ModelState.IsValid)
            {
                string errors = string.Join("; ", ModelState.Values
                                   .SelectMany(x => x.Errors)
                                   .Select(x => x.ErrorMessage));
                return BadRequest(errors);
            }

            var idCita = await _serviceCita.AddAsync(dto);
            // Al terminar se muestra el comprobante de la reserva
            return Json(new
            {
                mensaje = _textos["Registrada", idCita].Value,
                url = Url.Action("Details", new { id = idCita })
            });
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
    
        /*********************************************************************/
        // Ciclo de vida de la reserva: cambiar estado, cancelar y reprogramar.
        // Las reglas (qué estado sigue, plazo de 24 h del cliente, disponibilidad)
        // están en ServiceCita; aquí solo se revisa que la cita sea visible para
        // quien la gestiona, igual que en Details.
        /*********************************************************************/

        // La cita si el usuario puede verla: admin todas, encargado las de su artista, cliente las suyas
        private async Task<CitaDTO?> CitaPermitida(int id)
        {
            if (User.IsInRole("Administrador"))
                return await _serviceCita.FindDetalleAsync(id);
            if (User.IsInRole("Encargado"))
                return await _serviceCita.FindByIdAsync(id, IdEncargado);
            var cita = await _serviceCita.FindDetalleAsync(id);
            return cita != null && cita.IdCliente == IdUsuario ? cita : null;
        }

        // Botones del detalle según el estado actual y el rol
        private async Task CargarAcciones(CitaDTO cita)
        {
            var estados = await _serviceCita.ListEstadosAsync();
            var siguientes = _serviceCita.EstadosSiguientes(cita.IdEstadoCita);
            var esCliente = User.IsInRole("Cliente");
            ViewBag.EstadosSiguientes = estados
                .Where(e => siguientes.Contains(e.IdEstadoCita))
                // El cliente solo ve la opción de cancelar (estado 5)
                .Where(e => !esCliente || e.IdEstadoCita == 5)
                .ToList();
            ViewBag.Reprogramable = _serviceCita.EsReprogramable(cita.IdEstadoCita);
        }

        // POST: Cita/CambiarEstado (también cancela: idEstado = 5)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id, int idEstado)
        {
            if (await CitaPermitida(id) == null)
                return RedirectToAction("Index");

            var error = await _serviceCita.CambiarEstadoAsync(id, idEstado, User.IsInRole("Cliente"));
            TempData["Mensaje"] = error == null
                ? SweetAlertHelper.Mensaje(_textos["Reserva"].Value, _textos["EstadoActualizado"].Value, SweetAlertMessageType.success)
                : SweetAlertHelper.Mensaje(_textos["Reserva"].Value, error, SweetAlertMessageType.error);
            return RedirectToAction("Details", new { id });
        }

        // GET: Cita/Reprogramar/5
        public async Task<IActionResult> Reprogramar(int id)
        {
            var cita = await CitaPermitida(id);
            if (cita == null)
                return RedirectToAction("Index");
            if (!_serviceCita.EsReprogramable(cita.IdEstadoCita))
            {
                TempData["Mensaje"] = SweetAlertHelper.Mensaje(_textos["Reprogramar"].Value,
                    _textos["NoReprogramable"].Value, SweetAlertMessageType.warning);
                return RedirectToAction("Details", new { id });
            }
            return View(cita);
        }

        // POST: Cita/Reprogramar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reprogramar(int id, DateOnly fecha, TimeOnly? horaInicio)
        {
            var cita = await CitaPermitida(id);
            if (cita == null)
                return RedirectToAction("Index");

            string? error = horaInicio == null
                ? _textos["SeleccioneHora"].Value
                : await _serviceCita.ReprogramarAsync(id, fecha, horaInicio.Value, User.IsInRole("Cliente"));
            if (error != null)
            {
                ViewBag.NotificationMessage = SweetAlertHelper.Mensaje(_textos["Reprogramar"].Value, error, SweetAlertMessageType.error);
                return View(cita);
            }
            TempData["Mensaje"] = SweetAlertHelper.Mensaje(_textos["Reprogramar"].Value,
                _textos["ReprogramadaOk"].Value, SweetAlertMessageType.success);
            return RedirectToAction("Details", new { id });
        }
    }
}
