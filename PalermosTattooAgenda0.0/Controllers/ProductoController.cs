using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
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
    public class ProductoController : Controller
    {
        private readonly IServiceProducto _serviceProducto;
        private readonly IServiceCategoria _serviceCategoria;
        private readonly IServiceReporte _serviceReporte;
        private readonly ILogger<ProductoController> _logger;
        private readonly IWebHostEnvironment _env;
        private readonly IStringLocalizer<TextosProducto> _textos;
        private readonly IStringLocalizer<TextosDatos> _datos;
        public ProductoController(IServiceProducto servicioProducto, IWebHostEnvironment env, IServiceCategoria serviceCategoria,
            ILogger<ProductoController> logger,
            IStringLocalizer<TextosProducto> textos, IStringLocalizer<TextosDatos> datos, IServiceReporte serviceReporte)
        {
            _serviceProducto = servicioProducto;
            _serviceCategoria = serviceCategoria;
            _serviceReporte = serviceReporte;
            _env = env;
            _logger = logger;
            _textos = textos;
            _datos = datos;
        }
        // Categorías con el nombre en el idioma activo, para el <select>
        private async Task<IEnumerable<CategoriaDTO>> ListarCategorias()
        {
            var categorias = await _serviceCategoria.ListAsync();
            return categorias.Select(c => new CategoriaDTO
            {
                IdCategoriaProducto = c.IdCategoriaProducto,
                Nombre = _datos[c.Nombre].Value
            }).ToList();
        }
        // GET: LibroController
        public async Task<ActionResult> Index()
        {
            //Recibir el mensaje de TempData
            if (TempData.ContainsKey("Mensaje"))
            {
                ViewBag.NotificationMessage = TempData["Mensaje"];
            }
            ViewBag.ListCategorias = await _serviceCategoria.ListAsync();
            var collection = await _serviceProducto.ListAsync();
            return View(collection);
        }
        public async Task<IActionResult> buscarxCategoria(int IdCategoria, string? orden)
        {
            var collection = await _serviceProducto.ListAsync();
            if (IdCategoria != 0)
            {
                collection = await _serviceProducto.GetProductoByCategoria(IdCategoria) ?? new List<ProductoDTO>(); ;
            }
            // Orden "vendidos": de más a menos unidades vendidas en facturas en firme
            if (orden == "vendidos")
            {
                var vendidos = await _serviceReporte.UnidadesVendidasPorProductoAsync();
                collection = collection
                    .OrderByDescending(p => vendidos.GetValueOrDefault(p.IdProducto))
                    .ThenBy(p => p.Nombre)
                    .ToList();
            }
            return PartialView("_ListProductos", collection);
        }
        [Authorize(Roles = "Administrador,Encargado")]
        public async Task<ActionResult> IndexAdmin(int? page)
        {
            if (TempData.ContainsKey("Mensaje"))
            {
                ViewBag.NotificationMessage = TempData["Mensaje"];
            }
            var collection = await _serviceProducto.ListAsyncAdmin();
            return View(collection.ToPagedList(page ?? 1, 5));
        }
        // GET: LibroController/Details/5
        public async Task<ActionResult> Details(int? id)
        {
            try
            {
                if (id == null)
                {
                    return RedirectToAction("IndexAdmin");
                }
                var @object = await _serviceProducto.FindByIdAsync(id.Value);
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
        // GET: LibroController/Create
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Create()
        {

            var categorias = await ListarCategorias();
            ViewBag.ListCategorias = new SelectList(
                 items: categorias,
                 dataValueField: nameof(CategoriaDTO.IdCategoriaProducto),
                 dataTextField: nameof(CategoriaDTO.Nombre));
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Create(ProductoDTO dto, IFormFile? imageFile)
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
                    Path.Combine(_env.WebRootPath,"images","nophoto.png"));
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
                var categorias = await ListarCategorias();
                ViewBag.ListCategorias = new SelectList(
                     items: categorias,
                     dataValueField: nameof(CategoriaDTO.IdCategoriaProducto),
                     dataTextField: nameof(CategoriaDTO.Nombre));

                return View(dto);
            }
            await _serviceProducto.AddAsync(dto);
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
            var @object = await _serviceProducto.FindByIdAsync(id);

            var categorias = await ListarCategorias();
            if (@object == null) {
                return RedirectToAction("IndexAdmin");
            }
            else
            {
                
           
                ViewBag.ListCategorias = new SelectList(
                        items: categorias,
                        dataValueField: nameof(CategoriaDTO.IdCategoriaProducto),
                        dataTextField: nameof(CategoriaDTO.Nombre),
                        selectedValue: @object.IdCategoriaProducto
                    );
            return View(@object);
            }
        }
        // POST: LibroController/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Edit(int id, ProductoDTO dto, IFormFile? imageFile)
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
                    var actual = await _serviceProducto.FindByIdAsync(id);
                    dto.Imagen = actual.Imagen;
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


                var categorias = await ListarCategorias();
                ViewBag.ListCategorias = new SelectList(
                    
                     items: categorias,
                     dataValueField: nameof(CategoriaDTO.IdCategoriaProducto),
                     dataTextField: nameof(CategoriaDTO.Nombre),
                     selectedValue: dto.IdCategoriaProducto);

                return View(dto);
            }
            else
            {
                await _serviceProducto.UpdateAsync(id, dto);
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
            await _serviceProducto.DeleteAsync(id);
            TempData["Mensaje"] = Util.SweetAlertHelper.Mensaje(
                _textos["Inactivar"].Value,
                _textos["Desactivado"].Value, Util.SweetAlertMessageType.success);
            return RedirectToAction("IndexAdmin");
        }
        [Authorize(Roles = "Administrador,Encargado")]
        public async Task<IActionResult> GetProductoByName(string filtro)
        {
            var collection = await _serviceProducto.FindByNameAsync(filtro);
            return Json(collection.Select(p => new
            {
                p.IdProducto,
                p.Nombre,
                p.Precio,
                p.Stock,
                p.Imagen
            }));
        }
    }
}