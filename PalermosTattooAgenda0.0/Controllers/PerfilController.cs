using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using PalermoAgenda.Application.Services.Interfaces;
using PalermosTattooAgenda0.Web.Resources;
using PalermosTattooAgenda0.Web.Util;
using PalermosTattooAgenda0.Web.ViewModels;
using System.Security.Claims;

namespace PalermosTattooAgenda0.Web.Controllers
{
    // Mi perfil: cualquier usuario con sesión consulta y edita SOLO sus propios datos.
    // El id nunca viene de la URL: siempre se toma de la cookie (claim).
    [Authorize]
    public class PerfilController : Controller
    {
        private readonly IServiceUsuario _serviceUsuario;
        private readonly ILogger<PerfilController> _logger;
        private readonly IStringLocalizer<TextosPerfil> _textos;

        private int IdUsuario => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        public PerfilController(IServiceUsuario serviceUsuario, ILogger<PerfilController> logger,
            IStringLocalizer<TextosPerfil> textos)
        {
            _serviceUsuario = serviceUsuario;
            _logger = logger;
            _textos = textos;
        }

        // GET: Perfil
        public async Task<IActionResult> Index()
        {
            if (TempData.ContainsKey("Mensaje"))
                ViewBag.NotificationMessage = TempData["Mensaje"];
            var usuario = await _serviceUsuario.FindByIdAsync(IdUsuario);
            return View(usuario);
        }

        // GET: Perfil/Edit
        public async Task<IActionResult> Edit()
        {
            var usuario = await _serviceUsuario.FindByIdAsync(IdUsuario);
            var vm = new ViewModelPerfil
            {
                Identificacion = usuario.Identificacion,
                Email = usuario.Email,
                Nombre = usuario.Nombre,
                Telefono = usuario.Telefono,
                Direccion = usuario.Direccion,
                FechaNacimiento = usuario.FechaNacimiento
            };
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ViewModelPerfil vm)
        {
            var usuario = await _serviceUsuario.FindByIdAsync(IdUsuario);
            // Solo lectura: se vuelven a tomar de la BD, no del formulario
            vm.Identificacion = usuario.Identificacion;
            vm.Email = usuario.Email;

            // El cliente debe ser mayor de edad (misma regla del registro)
            if (User.IsInRole("Cliente") && vm.FechaNacimiento.HasValue &&
                vm.FechaNacimiento.Value > DateOnly.FromDateTime(DateTime.Today.AddYears(-18)))
                ModelState.AddModelError(nameof(vm.FechaNacimiento), _textos["MayorEdad"].Value);

            if (!ModelState.IsValid)
                return View(vm);

            usuario.Nombre = vm.Nombre;
            usuario.Telefono = vm.Telefono;
            usuario.Direccion = vm.Direccion;
            usuario.FechaNacimiento = vm.FechaNacimiento!.Value;
            await _serviceUsuario.ActualizarPerfilAsync(usuario);
            _logger.LogInformation("Perfil actualizado: {Email}", usuario.Email);

            // El nombre viaja en la cookie: se renueva para que el menú muestre el nombre nuevo
            await RenovarNombreEnCookie(vm.Nombre);

            TempData["Mensaje"] = SweetAlertHelper.Mensaje(
                _textos["MiPerfil"].Value, _textos["PerfilActualizado"].Value, SweetAlertMessageType.success);
            return RedirectToAction("Index");
        }

        // GET: Perfil/CambiarPassword
        public IActionResult CambiarPassword()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarPassword(ViewModelCambiarPassword vm)
        {
            if (!ModelState.IsValid)
                return View(vm);

            var cambiada = await _serviceUsuario.CambiarPasswordAsync(IdUsuario, vm.PasswordActual, vm.PasswordNueva);
            if (!cambiada)
            {
                ModelState.AddModelError(nameof(vm.PasswordActual), _textos["PasswordActualIncorrecta"].Value);
                return View(vm);
            }
            _logger.LogInformation("Contraseña cambiada: usuario {Id}", IdUsuario);

            TempData["Mensaje"] = SweetAlertHelper.Mensaje(
                _textos["MiPerfil"].Value, _textos["PasswordCambiada"].Value, SweetAlertMessageType.success);
            return RedirectToAction("Index");
        }

        // Copia los claims actuales cambiando solo el nombre y vuelve a firmar la cookie
        private async Task RenovarNombreEnCookie(string nombre)
        {
            var claims = User.Claims.Where(c => c.Type != ClaimTypes.Name).ToList();
            claims.Add(new Claim(ClaimTypes.Name, nombre));
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity), new AuthenticationProperties { AllowRefresh = true });
        }
    }
}
