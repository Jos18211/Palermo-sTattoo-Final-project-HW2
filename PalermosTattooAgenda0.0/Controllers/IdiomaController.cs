using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace PalermosTattooAgenda0.Web.Controllers
{
    public class IdiomaController : Controller
    {
        // POST: Idioma/Cambiar (botones ES / EN del menú)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Cambiar(string cultura, string returnUrl)
        {
            if (cultura != "es-CR" && cultura != "en-US")
                cultura = "es-CR";

            // Cookie de un año: conserva el idioma entre páginas y sesiones
            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(cultura)),
                new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax
                });

            // Solo se regresa a páginas de este mismo sitio
            if (!Url.IsLocalUrl(returnUrl))
                returnUrl = "/";
            return LocalRedirect(returnUrl);
        }
    }
}
