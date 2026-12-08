using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using PalermoAgenda.Application.Services.Implementations;
using PalermoAgenda.Application.Services.Interfaces;
using Microsoft.AspNetCore.Mvc.Rendering;
using PalermoAgenda.Application.DTOs;
using PalermosTattooAgenda0.Web.Resources;
using PalermosTattooAgenda0.Web.Util;
using PalermosTattooAgenda0.Web.ViewModels;
using System.Security.Claims;

namespace PalermosTattooAgenda0.Web.Controllers
{
    [Authorize(Roles = "Administrador,Encargado")]
    public class UsuarioController : Controller
    {
        private readonly IServiceUsuario _serviceUsuario;
        private readonly IStringLocalizer<TextosUsuario> _textos;
        private readonly IServiceArtista _serviceArtista;

        public UsuarioController(IServiceUsuario serviceUsuario,
            IStringLocalizer<TextosUsuario> textos, IServiceArtista serviceArtista)
        {
            _serviceUsuario = serviceUsuario;
            _textos = textos;
            _serviceArtista = serviceArtista;
        }

        // Artistas activos para el select del encargado
        private async Task CargarArtistas(int? seleccionado)
        {
            var artistas = await _serviceArtista.ListAsync();
            ViewBag.ListArtistas = new SelectList(artistas, "IdArtista", "Nombre", seleccionado);
        }

        // GET: ArtistaController

        [Authorize(Roles = "Administrador")]
        public async Task<ActionResult> Index()
        {
            //Recibir Mensaje
            if (TempData.ContainsKey("Mensaje"))
            {
                ViewBag.NotificationMessage = TempData["Mensaje"];
            }
            ViewData["Title"] = _textos["Titulo"].Value;
            ViewBag.Titulo = _textos["Lista"].Value;
            var collection = await _serviceUsuario.ListAsync();
            // Nombre del artista de cada encargado (incluye artistas inactivos)
            ViewBag.Artistas = (await _serviceArtista.ListAsyncAdmin())
                                .ToDictionary(a => a.IdArtista, a => a.Nombre);
            return View(collection);
        }

        [Authorize(Roles = "Administrador")]
        public ActionResult Enviar()
        {
            //Procesamiento
            TempData["Mensaje"] = Util.SweetAlertHelper.Mensaje(_textos["Enviar"].Value, _textos["MensajeEnviado"].Value, Util.SweetAlertMessageType.success);
            //return View();
            return RedirectToAction("Index");
        }

        // GET: ArtistaController/Details/5
        [Authorize(Roles = "Administrador")]
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return RedirectToAction("Index");
            }
            var @object = await _serviceUsuario.FindByIdAsync(id.Value);
            if (@object == null)
            {
                throw new Exception(_textos["NoExiste"].Value);
            }
            return View(@object);
        }

        // GET: ArtistaController/Create
        [Authorize(Roles = "Administrador")]
        public async Task<ActionResult> Create()
        {
            await CargarArtistas(null);
            return View();
        }

        // POST: ArtistaController/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<ActionResult> Create(ViewModelEncargado vm)
        {
            // Mismas reglas del registro de clientes
            if (vm.FechaNacimiento.HasValue &&
                vm.FechaNacimiento.Value > DateOnly.FromDateTime(DateTime.Today.AddYears(-18)))
                ModelState.AddModelError(nameof(vm.FechaNacimiento), _textos["MayorEdad"].Value);
            if (!string.IsNullOrWhiteSpace(vm.Email) && await _serviceUsuario.ExisteEmailAsync(vm.Email))
                ModelState.AddModelError(nameof(vm.Email), _textos["EmailRepetido"].Value);
            if (!string.IsNullOrWhiteSpace(vm.Identificacion) && await _serviceUsuario.ExisteIdentificacionAsync(vm.Identificacion))
                ModelState.AddModelError(nameof(vm.Identificacion), _textos["IdentificacionRepetida"].Value);

            if (!ModelState.IsValid)
            {
                await CargarArtistas(vm.IdArtista);
                return View(vm);
            }

            var dto = new UsuarioDTO
            {
                Identificacion = vm.Identificacion,
                Nombre = vm.Nombre,
                Telefono = vm.Telefono,
                Email = vm.Email,
                Direccion = vm.Direccion,
                FechaNacimiento = vm.FechaNacimiento!.Value,
                IdArtista = vm.IdArtista
            };
            await _serviceUsuario.CrearEncargadoAsync(dto, vm.Password);

            TempData["Mensaje"] = SweetAlertHelper.Mensaje(
                _textos["Usuarios"].Value, _textos["EncargadoCreado", vm.Nombre].Value, SweetAlertMessageType.success);
            return RedirectToAction(nameof(Index));
        }

        // GET: ArtistaController/Edit/5
        [Authorize(Roles = "Administrador")]
        public async Task<ActionResult> Edit(int id)
        {
            var usuario = await _serviceUsuario.FindByIdAsync(id);
            if (usuario == null)
                throw new Exception(_textos["NoExiste"].Value);
            var vm = new ViewModelUsuarioEditar
            {
                IdUsuario = usuario.IdUsuario,
                Identificacion = usuario.Identificacion,
                Email = usuario.Email,
                Nombre = usuario.Nombre,
                Telefono = usuario.Telefono,
                Direccion = usuario.Direccion,
                FechaNacimiento = usuario.FechaNacimiento,
                IdRol = usuario.IdRol,
                IdArtista = usuario.IdArtista,
                Estado = usuario.Estado
            };
            await CargarArtistas(usuario.IdArtista);
            return View(vm);
        }

        // POST: ArtistaController/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<ActionResult> Edit(int id, ViewModelUsuarioEditar vm)
        {
            var usuario = await _serviceUsuario.FindByIdAsync(id);
            if (usuario == null)
                throw new Exception(_textos["NoExiste"].Value);
            // Solo lectura: se vuelven a tomar de la BD, no del formulario
            vm.IdUsuario = usuario.IdUsuario;
            vm.Identificacion = usuario.Identificacion;
            vm.Email = usuario.Email;
            // El rol se puede cambiar entre Cliente y Encargado; el administrador conserva el suyo
            if (usuario.IdRol == 3 || (vm.IdRol != 1 && vm.IdRol != 2))
                vm.IdRol = usuario.IdRol;

            if (vm.IdRol == 2 && vm.IdArtista == null)
                ModelState.AddModelError(nameof(vm.IdArtista), _textos["SeleccioneArtista"].Value);
            // El administrador no puede inactivarse a sí mismo (se quedaría sin acceso)
            if (!vm.Estado && id.ToString() == User.FindFirstValue(ClaimTypes.NameIdentifier))
                ModelState.AddModelError(nameof(vm.Estado), _textos["NoInactivarseASiMismo"].Value);

            if (!ModelState.IsValid)
            {
                await CargarArtistas(vm.IdArtista);
                return View(vm);
            }

            usuario.Nombre = vm.Nombre;
            usuario.Telefono = vm.Telefono;
            usuario.Direccion = vm.Direccion;
            usuario.FechaNacimiento = vm.FechaNacimiento!.Value;
            usuario.Estado = vm.Estado;
            usuario.IdRol = vm.IdRol;
            usuario.IdArtista = vm.IdRol == 2 ? vm.IdArtista : null;
            await _serviceUsuario.ActualizarUsuarioAsync(usuario);

            TempData["Mensaje"] = SweetAlertHelper.Mensaje(
                _textos["Usuarios"].Value, _textos["UsuarioActualizado", vm.Nombre].Value, SweetAlertMessageType.success);
            return RedirectToAction(nameof(Index));
        }

        // GET: ArtistaController/Delete/5
        [Authorize(Roles = "Administrador")]
        public ActionResult Delete(int id)
        {
            return View();
        }

        // POST: ArtistaController/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public ActionResult Delete(int id, IFormCollection collection)
        {
            try
            {
                return RedirectToAction(nameof(Index));
            }
            catch
            {
                return View();
            }
        }
        public async Task<IActionResult> GetClienteByName(string filtro)
        {
            var collection = await _serviceUsuario.FindByNombreRolAsync(filtro);
            return Json(collection.Select(u => new { u.IdUsuario, u.Nombre, u.Identificacion, u.Email }));
        }


    }
}