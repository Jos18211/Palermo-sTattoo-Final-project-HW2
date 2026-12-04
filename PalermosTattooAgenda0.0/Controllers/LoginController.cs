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
    }
}

