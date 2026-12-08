using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using PalermoAgenda.Application.DTOs;
using PalermoAgenda.Application.Services.Interfaces;
using PalermosTattooAgenda0.Web.Resources;
using PalermosTattooAgenda0.Web.Util;
using PalermosTattooAgenda0.Web.ViewModels;
using System.Security.Claims;


namespace PalermosTattooAgenda0.Web.Controllers
{
    public class LoginController : Controller
    {
        private readonly IServiceUsuario _serviceUsuario;
        private readonly ILogger<LoginController> _logger;
        private readonly IStringLocalizer<TextosLogin> _textos;

        public LoginController(IServiceUsuario serviceUsuario, ILogger<LoginController> logger,
            IStringLocalizer<TextosLogin> textos)
        {
            _serviceUsuario = serviceUsuario;
            _logger = logger;
            _textos = textos;
        }

        [HttpGet]
        public IActionResult Index(string? returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            if (TempData.ContainsKey("Mensaje"))
                ViewBag.NotificationMessage = TempData["Mensaje"];
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LogIn(ViewModelLogin viewModelLogin, string? returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            if (!ModelState.IsValid)
            {
                return View("Index", viewModelLogin);
            }

            var usuarioLog = await _serviceUsuario.LoginAsync(viewModelLogin.User, viewModelLogin.Password);
            if (usuarioLog == null)
            {
                ViewBag.NotificationMessage = SweetAlertHelper.Mensaje(
                    _textos["Titulo"].Value, _textos["ErrorAcceso"].Value, SweetAlertMessageType.warning);
                _logger.LogInformation($"Error en login de {viewModelLogin.User}");
                return View("Index", viewModelLogin);
            }

            // Claims: datos del usuario que viajan en la cookie
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, usuarioLog.Nombre),
                new Claim(ClaimTypes.Role, usuarioLog.IdRolNavigation.Descripcion),
                new Claim(ClaimTypes.NameIdentifier, usuarioLog.IdUsuario.ToString())
            };
            // Solo el encargado tiene artista (sucursal) asignado
            if (usuarioLog.IdArtista != null)
            {
                claims.Add(new Claim("IdArtista", usuarioLog.IdArtista.Value.ToString()));
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity), new AuthenticationProperties { AllowRefresh = true });
            _logger.LogInformation($"Conexión correcta de {viewModelLogin.User}");

            // Regresa a la página que pidió antes del login, solo si es del mismo sitio
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }
            return RedirectToAction("Index", "Home");
        }

        // Solo el usuario conectado puede cerrar sesión
        [Authorize]
        public async Task<IActionResult> LogOff()
        {
            _logger.LogInformation($"Desconexión de {User.Identity!.Name}");
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }

        public IActionResult Forbidden()
        {
            return View();
        }

        // GET: Login/Registro -> cualquier visitante puede crear su cuenta de cliente
        [HttpGet]
        public IActionResult Registro()
        {
            if (User.Identity!.IsAuthenticated)
                return RedirectToAction("Index", "Home");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Registro(ViewModelRegistro vm)
        {
            // Reglas que no cubren las DataAnnotations
            if (vm.FechaNacimiento.HasValue &&
                vm.FechaNacimiento.Value > DateOnly.FromDateTime(DateTime.Today.AddYears(-18)))
                ModelState.AddModelError(nameof(vm.FechaNacimiento), _textos["MayorEdad"].Value);

            if (!string.IsNullOrWhiteSpace(vm.Email) && await _serviceUsuario.ExisteEmailAsync(vm.Email))
                ModelState.AddModelError(nameof(vm.Email), _textos["EmailRepetido"].Value);

            if (!string.IsNullOrWhiteSpace(vm.Identificacion) && await _serviceUsuario.ExisteIdentificacionAsync(vm.Identificacion))
                ModelState.AddModelError(nameof(vm.Identificacion), _textos["IdentificacionRepetida"].Value);

            if (!ModelState.IsValid)
                return View(vm);

            var dto = new UsuarioDTO
            {
                Identificacion = vm.Identificacion,
                Nombre = vm.Nombre,
                Telefono = vm.Telefono,
                Email = vm.Email,
                Direccion = vm.Direccion,
                FechaNacimiento = vm.FechaNacimiento!.Value
            };
            await _serviceUsuario.RegistrarClienteAsync(dto, vm.Password);
            _logger.LogInformation("Cliente registrado: {Email}", vm.Email);

            // Al login con el mensaje de éxito; ahí inicia sesión con su nueva cuenta
            TempData["Mensaje"] = SweetAlertHelper.Mensaje(
                _textos["Registro"].Value, _textos["RegistroExitoso"].Value, SweetAlertMessageType.success);
            return RedirectToAction("Index");
        }
    }
}

