using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using PalermoAgenda.Application.Services.Implementations;
using PalermoAgenda.Application.Services.Interfaces;
using PalermosTattooAgenda0.Web.Resources;

namespace PalermosTattooAgenda0.Web.Controllers
{
    [Authorize(Roles = "Administrador,Encargado")]
    public class UsuarioController : Controller
    {
        private readonly IServiceUsuario _serviceUsuario;
        private readonly IStringLocalizer<TextosUsuario> _textos;

        public UsuarioController(IServiceUsuario serviceUsuario,
            IStringLocalizer<TextosUsuario> textos)
        {
            _serviceUsuario = serviceUsuario;
            _textos = textos;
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
        public ActionResult Create()
        {
            return View();
        }

        // POST: ArtistaController/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public ActionResult Create(IFormCollection collection)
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

        // GET: ArtistaController/Edit/5
        [Authorize(Roles = "Administrador")]
        public ActionResult Edit(int id)
        {
            return View();
        }

        // POST: ArtistaController/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public ActionResult Edit(int id, IFormCollection collection)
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