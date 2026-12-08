using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.Mvc.Rendering;
using PalermoAgenda.Application.DTOs;
using PalermoAgenda.Application.Services.Implementations;
using PalermoAgenda.Application.Services.Interfaces;
using X.PagedList.Extensions;
using PalermosTattooAgenda0.Web.Resources;

namespace PalermosTattooAgenda0.Web.Controllers
{
    public class ServicioController : Controller
    {
        private readonly IServiceServicio _serviceServicio;
        private readonly IWebHostEnvironment _env;
        private readonly IStringLocalizer<TextosServicio> _textos;
        private readonly IStringLocalizer<TextosDatos> _datos;
        public ServicioController(IServiceServicio serviceServicio, IWebHostEnvironment env,
            IStringLocalizer<TextosServicio> textos, IStringLocalizer<TextosDatos> datos)
        {
            _serviceServicio = serviceServicio;
            _env = env;
            _textos = textos;
            _datos = datos;
        }

        // GET: Servicio
        public async Task<ActionResult> Index()
        {
            var collection =
                await _serviceServicio.ListAsync();
            ViewBag.Estilos = collection.Select(s => s.Estilo).Distinct().OrderBy(e => e).ToList();
            return View(collection);
        }

        // GET: Servicio/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            if (id == null)
            {
                return RedirectToAction("Index");
            }
            var @object = await _serviceServicio
                .FindByIdAsync(id.Value);
            if (@object == null)
            {
                throw new Exception(_textos["NoExiste"].Value);
            }
            return View(@object);
        }
        // Se guarda el valor en español; solo se traduce el texto que se muestra
        private List<SelectListItem> ListaTraducida(string[] valores, string? seleccionado)
            => valores.Select(v => new SelectListItem(_datos[v].Value, v, v == seleccionado)).ToList();

        private void CargarListas(string? estilo = null, string? complejidad = null)
        {
            var estilos = new[] { "Blackwork", "Fine line", "Realismo a color",
                          "Tradicional", "Personalizado", "Retoque" };
            var complejidades = new[] { "Baja", "Media", "Alta" };
            ViewBag.ListEstilos = ListaTraducida(estilos, estilo);
            ViewBag.ListComplejidad = ListaTraducida(complejidades, complejidad);
        }


        public async Task<IActionResult> buscarxEstilo(string estilo)
        {
            var collection = await _serviceServicio.ListAsync();
            if ( !string.IsNullOrEmpty(estilo))
            {
                collection = await _serviceServicio.GetServicioByEstilo(estilo) ?? new List<ServicioDTO>(); ;
            }
            return PartialView("_ListServicios", collection);
        }
        [Authorize(Roles = "Administrador,Encargado")]
        public async Task<ActionResult> IndexAdmin(int? page)
        {
            if (TempData.ContainsKey("Mensaje"))
            {
                ViewBag.NotificationMessage = TempData["Mensaje"];
            }
            var collection = await _serviceServicio.ListAsyncAdmin();
            return View(collection.ToPagedList(page ?? 1, 5));
        }
      
        // GET: LibroController/Create
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Create()
        {
            CargarListas();

            return View(new ServicioDTO { Estado = true });

        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Create(ServicioDTO dto, IFormFile? imageFile)
        {
            MemoryStream target = new MemoryStream();
            // Cuando es Insert Image viene en null porque se pasa diferente
            if (dto.Imagen == null)
            {
                if (imageFile != null)
                {
                    imageFile.OpenReadStream().CopyTo(target);
                    dto.Imagen = target.ToArray();
                    ModelState.Remove("Imagen");
                }
                else
                {
                    dto.Imagen = await System.IO.File.ReadAllBytesAsync(
                    Path.Combine(_env.WebRootPath, "images", "nophoto.png"));
                }
            }
            if (!ModelState.IsValid)
            {
                // Lee del ModelState todos los errores que
                // vienen para el lado del server
                string errors = string.Join("; ", ModelState.Values
                                   .SelectMany(x => x.Errors)
                                   .Select(x => x.ErrorMessage));
                ViewBag.NotificationMessage = Util.SweetAlertHelper.Mensaje(_textos["Titulo"].Value, errors, Util.SweetAlertMessageType.error);
                // Response errores

                CargarListas(dto.Estilo, dto.Complejidad);

                return View(dto);
            }
            await _serviceServicio.AddAsync(dto);
            //ViewBag.NotificationMessage= Util.SweetAlertHelper.Mensaje(
            //    "Crear Libro",
            //    "Libro creado", Util.SweetAlertMessageType.success);
            TempData["Mensaje"] = Util.SweetAlertHelper.Mensaje(
                _textos["Crear"].Value,
                _textos["Creado"].Value, Util.SweetAlertMessageType.success);
            return RedirectToAction("IndexAdmin");
        }
        // GET: LibroController/Edit/5
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Edit(int id)
        {
            var @object = await _serviceServicio.FindByIdAsync(id);

     
            if (@object == null)
            {
                return RedirectToAction("IndexAdmin");
            }
            else
            {
               CargarListas(@object.Estilo, @object.Complejidad);

                return View(@object);
            }
        }
        // POST: LibroController/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Edit(int id, ServicioDTO dto, IFormFile? imageFile)
        {


            MemoryStream target = new MemoryStream();
            // Cuando es Insert Image viene en null porque se pasa diferente
            if (dto.Imagen == null)
            {

                if (imageFile != null)
                {
                    imageFile.OpenReadStream().CopyTo(target);
                    dto.Imagen = target.ToArray();
                    ModelState.Remove("Imagen");
                }
                else
                {
                    var actual = await _serviceServicio.FindByIdAsync(id);
                    dto.Imagen = actual?.Imagen ?? await System.IO.File.ReadAllBytesAsync(
                    Path.Combine(_env.WebRootPath, "images", "nophoto.png"));
                }

            }

            if (!ModelState.IsValid)
            {
                // Lee del ModelState todos los errores que
                // vienen para el lado del server
                string errors = string.Join("; ", ModelState.Values
                                   .SelectMany(x => x.Errors)
                                   .Select(x => x.ErrorMessage));
                ViewBag.NotificationMessage = Util.SweetAlertHelper.Mensaje(_textos["Titulo"].Value, errors, Util.SweetAlertMessageType.error);

               CargarListas(dto.Estilo, dto.Complejidad);


                return View(dto);
            }
            else
            {
                await _serviceServicio.UpdateAsync(id, dto);
                TempData["Mensaje"] = Util.SweetAlertHelper.Mensaje(
                _textos["Editar"].Value,
                _textos["Actualizado"].Value, Util.SweetAlertMessageType.success);
                return RedirectToAction("IndexAdmin");
            }
        }

        // POST: LibroController/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Delete(int id)
        {
            await _serviceServicio.DeleteAsync(id);
            TempData["Mensaje"] = Util.SweetAlertHelper.Mensaje(
                _textos["Inactivar"].Value,
                _textos["Desactivado"].Value, Util.SweetAlertMessageType.success);
            return RedirectToAction("IndexAdmin");
        }
        [Authorize(Roles = "Administrador,Encargado")]
        public async Task<IActionResult> GetServicioByName(string filtro)
        {
            var collection = await _serviceServicio.FindByNameAsync(filtro);
            return Json(collection.Select(p => new
            {
                p.IdServicio,
                p.Nombre,
                p.Precio,   
                p.Imagen
            }));
        }
    }
}
