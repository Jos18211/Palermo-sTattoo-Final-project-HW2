using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Localization;
using PalermoAgenda.Application.DTOs;
using PalermoAgenda.Application.Services.Interfaces;
using PalermosTattooAgenda0.Web.Resources;
using PalermosTattooAgenda0.Web.Util;
using QuestPDF.Fluent;
using System.Security.Claims;
using System.Text.Json;

namespace PalermosTattooAgenda0.Web.Controllers
{
    // Cualquier usuario con sesión: el cliente ve sus facturas, el encargado las de su artista
    // y el administrador todas. Facturar y el carrito quedan solo para el encargado.
    [Authorize]
    public class FacturaController : Controller
    {
        private readonly IServiceProducto _serviceProducto;
        private readonly IServiceFactura _serviceFactura;
        private readonly IServiceUsuario _serviceUsuario;
        private readonly IServiceArtista _serviceArtista;
        private readonly IServiceServicio _serviceServicio;
        private readonly IServiceCorreo _serviceCorreo;
        private readonly ILogger<FacturaController> _logger;
        private readonly IStringLocalizer<TextosFactura> _textos;
        // El encargado es el usuario que inició sesión (claim guardado en LoginController)
        private int IdEncargado => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        // Mismo claim; con este nombre se lee mejor cuando quien consulta es el cliente
        private int IdUsuario => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        public FacturaController(IServiceProducto serviceProducto,
                             IServiceFactura serviceFactura,
                             IServiceUsuario serviceUsuario, IServiceArtista serviceArtista,
                             IServiceServicio serviceServicio,
                             IServiceCorreo serviceCorreo, ILogger<FacturaController> logger,
            IStringLocalizer<TextosFactura> textos)
        {
            _serviceCorreo = serviceCorreo;
            _logger = logger;
            _serviceServicio = serviceServicio;
            _textos = textos;
            _serviceProducto = serviceProducto;
            _serviceFactura = serviceFactura;
            _serviceUsuario = serviceUsuario;
            _serviceArtista = serviceArtista;
        }
        // GET: FacturaController
        public async Task<ActionResult> Index()
        {
            ICollection<FacturaDTO> collection;
            if (User.IsInRole("Administrador"))
                collection = await _serviceFactura.ListAsync();                     // todas
            else if (User.IsInRole("Encargado"))
                collection = await _serviceFactura.ListByEncargadoAsync(IdEncargado); // las de su artista
            else
                collection = await _serviceFactura.ListByClienteAsync(IdUsuario);     // solo las suyas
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
                var @object = await _serviceFactura.FindByIdAsync(id.Value);
                // Solo se muestran las facturas de la sucursal del encargado (también por URL)
                if (@object == null)
                {
                    throw new Exception(_textos["NoExiste"].Value);
                }
                // El cliente solo ve las suyas (también escribiendo la URL)
                if (User.IsInRole("Cliente") && @object.IdCliente != IdUsuario)
                {
                    throw new Exception(_textos["NoExiste"].Value);
                }
                // El encargado solo ve las de su artista; el administrador ve todas
                if (User.IsInRole("Encargado"))
                {
                    var encargado = await _serviceUsuario.FindByIdAsync(IdEncargado);
                    if (@object.IdArtista != encargado.IdArtista)
                    {
                        throw new Exception(_textos["NoExiste"].Value);
                    }
                }
                return View(@object);
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }
        }

        // GET: Factura/Comprobante/5 -> PDF de la factura (QuestPDF)
        // Mismas reglas que el detalle: cliente solo las suyas, encargado las de su artista, admin todas
        public async Task<IActionResult> Comprobante(int id)
        {
            var factura = await _serviceFactura.FindByIdAsync(id);
            if (factura == null)
                throw new Exception(_textos["NoExiste"].Value);
            if (User.IsInRole("Cliente") && factura.IdCliente != IdUsuario)
                throw new Exception(_textos["NoExiste"].Value);
            if (User.IsInRole("Encargado"))
            {
                var encargadoActual = await _serviceUsuario.FindByIdAsync(IdEncargado);
                if (factura.IdArtista != encargadoActual.IdArtista)
                    throw new Exception(_textos["NoExiste"].Value);
            }

            var pdf = await GenerarComprobante(factura);
            // inline: se abre en el navegador, desde ahí se puede imprimir o descargar
            Response.Headers.ContentDisposition = $"inline; filename=Factura-{id}.pdf";
            return File(pdf, "application/pdf");
        }

        // PDF de la factura en el idioma activo. Lo usan Comprobante y el correo al facturar.
        private async Task<byte[]> GenerarComprobante(FacturaDTO factura)
        {
            // Encargado responsable: el usuario ACTIVO con rol Encargado asignado al artista de la factura
            // (las cuentas inactivas, como las de los artistas en el script 07, no cuentan)
            var encargado = (await _serviceUsuario.ListAsync())
                                .FirstOrDefault(u => u.IdRol == 2 && u.Estado && u.IdArtista == factura.IdArtista);

            // Textos en el idioma activo: primero los de Factura, luego los comunes y los de datos
            var comun = HttpContext.RequestServices.GetRequiredService<IStringLocalizer<TextosComun>>();
            var datos = HttpContext.RequestServices.GetRequiredService<IStringLocalizer<TextosDatos>>();
            string Texto(string clave)
            {
                foreach (var loc in new IStringLocalizer[] { _textos, comun, datos })
                {
                    var t = loc[clave];
                    if (!t.ResourceNotFound) return t.Value;
                }
                return clave;
            }

            // Logo opcional: si existe wwwroot/images/logo.png se muestra en el encabezado
            var env = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
            var rutaLogo = Path.Combine(env.WebRootPath, "images", "logo.png");
            var rutaMarcaAgua = Path.Combine(env.WebRootPath, "images", "logo-marca-agua.png");
            return new ComprobanteFacturaPdf(factura, encargado?.Nombre, Texto, rutaLogo, rutaMarcaAgua).GeneratePdf();
        }

        // Al facturar en firme se le envía al cliente el comprobante en PDF.
        // Si el correo falla (sin SMTP, correo inválido) la factura ya quedó registrada:
        // solo se deja en el log, no se interrumpe la facturación.
        private async Task EnviarFacturaPorCorreo(int idFactura)
        {
            try
            {
                var factura = await _serviceFactura.FindByIdAsync(idFactura);
                var cliente = factura?.IdClienteNavigation;
                if (factura == null || cliente == null || string.IsNullOrWhiteSpace(cliente.Email))
                    return;
                var pdf = await GenerarComprobante(factura);
                var cuerpo = $"""
                    <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto">
                      <h2>{System.Net.WebUtility.HtmlEncode(_textos["CorreoTitulo"].Value)}</h2>
                      <p>{System.Net.WebUtility.HtmlEncode(_textos["CorreoCuerpo", cliente.Nombre, factura.IdFactura, "₡" + factura.Total.ToString("N2")].Value)}</p>
                      <p>Palermo's Tattoo</p>
                    </div>
                    """;
                await _serviceCorreo.EnviarAsync(cliente.Email,
                    _textos["CorreoAsunto", factura.IdFactura].Value, cuerpo,
                    pdf, $"Factura-{factura.IdFactura}.pdf");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo enviar la factura {IdFactura} por correo", idFactura);
            }
        }

        // GET: FacturaController/Create
        [Authorize(Roles = "Encargado")]
        public async Task<ActionResult> Create()
        {
            var nextReceiptNumber = await _serviceFactura.GetNextNumberFactura();
            ViewBag.CurrentReceipt = nextReceiptNumber;
            // Sucursal y encargado: se muestran, no se seleccionan
            var encargado = await _serviceUsuario.FindByIdAsync(IdEncargado);
            await CargarEncabezado(encargado);
            // Clear CarShopping
            TempData["CartShopping"] = null;
            TempData.Keep();
            return View(new FacturaDTO { IdArtista = encargado.IdArtista ?? 0 });
        }

        private async Task CargarEncabezado(UsuarioDTO encargado)
        {
            var sucursal = await _serviceArtista.FindByIdAsync(encargado.IdArtista ?? 0);
            ViewBag.NombreEncargado = encargado.Nombre;
            ViewBag.NombreSucursal = sucursal?.Nombre;
            // Servicios que ofrece la sucursal, para agregarlos al detalle
            ViewBag.Servicios = await _serviceServicio.ListByArtistaAsync(encargado.IdArtista ?? 0);
        }

        // GET: FacturaController/Facturar/5 -> precarga una proforma para facturarla
        [Authorize(Roles = "Encargado")]
        public async Task<ActionResult> Facturar(int id)
        {
            var encargado = await _serviceUsuario.FindByIdAsync(IdEncargado);
            var proforma = await _serviceFactura.FindByIdAsync(id);
            if (proforma == null || proforma.Estado != "Proforma" || proforma.IdArtista != encargado.IdArtista)
            {
                return RedirectToAction("Index");
            }
            ViewBag.CurrentReceipt = proforma.IdFactura;
            ViewBag.Proforma = true;
            await CargarEncabezado(encargado);
            // El detalle de la proforma pasa al carrito para seguir editándolo
            var lista = proforma.FacturaDetalle.Select(d => new FacturaDetalleDTO
            {
                IdProducto = d.IdProducto,
                NombreProducto = d.IdProductoNavigation?.Nombre,
                IdServicio = d.IdServicio,
                NombreServicio = d.IdServicioNavigation?.Nombre,
                Cantidad = d.Cantidad,
                PrecioUnitario = d.PrecioUnitario,
                Subtotal = d.PrecioUnitario * d.Cantidad
            }).ToList();
            TempData["CartShopping"] = JsonSerializer.Serialize(lista);
            TempData.Keep();
            proforma.FacturaDetalle = lista;
            return View("Create", proforma);
        }

        // POST: FacturaController/Create
        [Authorize(Roles = "Encargado")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(FacturaDTO factura, int? idProforma)
        {
            string json;
            try
            {
                // IdClient exist?
                var cliente = await _serviceUsuario.FindByIdAsync(factura.IdCliente);
                if (cliente == null)
                {
                    TempData.Keep();
                    return BadRequest(_textos["ClienteNoExiste"].Value);
                }
                // La sucursal siempre es la del encargado
                var encargado = await _serviceUsuario.FindByIdAsync(IdEncargado);
                factura.IdArtista = encargado.IdArtista ?? 0;
                if (factura.IdArtista <= 0)
                {
                    TempData.Keep();
                    return BadRequest(_textos["EncargadoSinArtista"].Value);
                }
                json = (string)TempData["CartShopping"]!;
                if (string.IsNullOrEmpty(json))
                {
                    TempData.Keep();
                    return BadRequest(_textos["SinDatos"].Value);
                }
                var lista = JsonSerializer.Deserialize<List<FacturaDetalleDTO>>(json!)!;
                if (lista.Count == 0)
                {
                    TempData.Keep();
                    return BadRequest(_textos["SinDatos"].Value);
                }
                //Agregar datos faltantes a la orden
                factura.IdFactura = 0;
                factura.FechaFactura = DateTime.Today;
                factura.Estado = "Firme";
                factura.FacturaDetalle = lista;
                factura.Subtotal = lista.Sum(p => p.Subtotal);
                factura.PorcentajeImpuesto = 13;
                factura.MontoImpuesto = lista.Sum(p => p.Impuesto);
                factura.Total = factura.Subtotal + factura.MontoImpuesto;

                // Pago: obligatorio al facturar en firme
                var metodos = new[] { "Efectivo", "Tarjeta", "SINPE" };
                if (string.IsNullOrEmpty(factura.MetodoPago) || !metodos.Contains(factura.MetodoPago))
                {
                    TempData.Keep();
                    return BadRequest(_textos["MetodoPagoRequerido"].Value);
                }
                if (factura.MetodoPago == "Efectivo")
                {
                    // En efectivo lo recibido debe cubrir el total; el vuelto se calcula aquí, no se confía en el navegador
                    if (factura.MontoRecibido == null || factura.MontoRecibido < factura.Total)
                    {
                        TempData.Keep();
                        return BadRequest(_textos["MontoInsuficiente", factura.Total.ToString("N2")].Value);
                    }
                    factura.Vuelto = factura.MontoRecibido - factura.Total;
                }
                else
                {
                    // Tarjeta o SINPE: se cobra exacto
                    factura.MontoRecibido = factura.Total;
                    factura.Vuelto = 0;
                }

                if (idProforma.HasValue)
                {
                    // Facturar proforma: misma fila, el cliente debe ser el de la proforma
                    var proforma = await _serviceFactura.FindByIdChangeAsync(idProforma.Value);
                    if (proforma == null || proforma.Estado != "Proforma" || proforma.IdArtista != factura.IdArtista)
                    {
                        TempData.Keep();
                        return BadRequest(_textos["ProformaNoExiste"].Value);
                    }
                    if (proforma.IdCliente != factura.IdCliente)
                    {
                        TempData.Keep();
                        return BadRequest(_textos["ClienteNoCorresponde"].Value);
                    }
                    factura.IdFactura = proforma.IdFactura;
                    factura.IdCita = proforma.IdCita;
                    await _serviceFactura.FacturarProformaAsync(factura);
                    await EnviarFacturaPorCorreo(factura.IdFactura);
                    return RedirectToAction("Index");
                }

                var idFactura = await _serviceFactura.AddAsync(factura);
                await EnviarFacturaPorCorreo(idFactura);
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                // Keep Cache data
                TempData.Keep();
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Roles = "Encargado")]
        public async Task<IActionResult> AddProducto(int id, int cantidad)
        {
            FacturaDetalleDTO detalle = new FacturaDetalleDTO();
            var lista = new List<FacturaDetalleDTO>();
            string json = "";
            
                var Producto = await _serviceProducto.FindByIdAsync(id);
            
            if (Producto == null || !Producto.Estado)
                {
                    TempData.Keep();
                    return BadRequest(_textos["ProductoNoDisponible"].Value);
                }
            FacturaDetalleDTO item = new FacturaDetalleDTO();
            //Cantidad de item a guardar
            detalle.Cantidad = cantidad;
            if (TempData["CartShopping"] != null)
            {
                json = (string)TempData["CartShopping"]!;
                lista = JsonSerializer.Deserialize<List<FacturaDetalleDTO>>(json!)!;
                //Buscar si existe en la compra
                item = lista.FirstOrDefault(o => o.IdProducto == id);
                if (item != null)
                {
                    detalle.Cantidad =item.Cantidad + cantidad;
                }
            }
            // Stock ??
            if (detalle.Cantidad > Producto.Stock)
            {
                TempData.Keep();
                return BadRequest(_textos["SinInventario"].Value);
            }
            else
            {
                if (item != null && item.Cantidad != 0)
                {
                    //Actualizar cantidad de libro existente
               
                    item.Cantidad += cantidad;
                    item.Subtotal = item.Cantidad * Producto.Precio;
                }
                else
                {
                    detalle.IdProducto = Producto.IdProducto;
                    detalle.NombreProducto=Producto.Nombre;
                    detalle.Cantidad = cantidad;
                    detalle.PrecioUnitario = Producto.Precio;
                    //Falta impuesto
                    detalle.Subtotal = (detalle.PrecioUnitario * detalle.Cantidad);
                    //Agregar al carrito de compras
                    lista.Add(detalle);
                }
                json = JsonSerializer.Serialize(lista);
                TempData["CartShopping"] = json;
            }
            TempData.Keep();
            return PartialView("_DetailFactura", lista);
        }
        [Authorize(Roles = "Encargado")]
        public IActionResult GetDetailFactura()
        {
            List<FacturaDetalleDTO> lista = new List<FacturaDetalleDTO>();
            string json = "";
            json = (string)TempData["CartShopping"]!;
            lista = JsonSerializer.Deserialize<List<FacturaDetalleDTO>>(json!)!;
            json = JsonSerializer.Serialize(lista);
            TempData["CartShopping"] = json;
            TempData.Keep();
            return PartialView("_DetailFactura", lista);
        }



        // GET: FacturaController/Edit/5
        [Authorize(Roles = "Encargado")]
        public ActionResult Edit(int id)
        {
            return View();
        }

        // POST: FacturaController/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Encargado")]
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

        // GET: FacturaController/Delete/5
        [Authorize(Roles = "Encargado")]
        public IActionResult DeleteProducto(int idProducto)
        {
            FacturaDetalleDTO OrdenDetalleDTO = new FacturaDetalleDTO();
            List<FacturaDetalleDTO> lista = new List<FacturaDetalleDTO>();
            string json = "";
            if (TempData["CartShopping"] != null)
            {
                json = (string)TempData["CartShopping"]!;
                lista = JsonSerializer.Deserialize<List<FacturaDetalleDTO>>(json!)!;
                //Eliminar de la lista segun el indice
                int idx = lista.FindIndex(p => p.IdProducto == idProducto);
                if (idx >= 0) {
                lista.RemoveAt(idx);
                }
                
                json = JsonSerializer.Serialize(lista);
                TempData["CartShopping"] = json;
            }
            TempData.Keep();
            // return Content("Ok");
            return PartialView("_DetailFactura", lista);
        }

        [Authorize(Roles = "Encargado")]
        public async Task<IActionResult> AddServicio(int id, int cantidad)
        {
            var lista = new List<FacturaDetalleDTO>();
            string json = "";
            if (cantidad <= 0)
            {
                TempData.Keep();
                return BadRequest(_textos["CantidadMayor"].Value);
            }
            // Solo servicios que ofrece la sucursal del encargado
            var encargado = await _serviceUsuario.FindByIdAsync(IdEncargado);
            var servicios = await _serviceServicio.ListByArtistaAsync(encargado.IdArtista ?? 0);
            var servicio = servicios.FirstOrDefault(s => s.IdServicio == id);
            if (servicio == null)
            {
                TempData.Keep();
                return BadRequest(_textos["ServicioNoDisponible"].Value);
            }
            if (TempData["CartShopping"] != null)
            {
                json = (string)TempData["CartShopping"]!;
                lista = JsonSerializer.Deserialize<List<FacturaDetalleDTO>>(json!)!;
            }
            //Buscar si ya existe en la factura
            var item = lista.FirstOrDefault(o => o.IdServicio == id);
            if (item != null)
            {
                item.Cantidad += cantidad;
                item.Subtotal = item.Cantidad * item.PrecioUnitario;
            }
            else
            {
                lista.Add(new FacturaDetalleDTO
                {
                    IdServicio = servicio.IdServicio,
                    NombreServicio = servicio.Nombre,
                    Cantidad = cantidad,
                    PrecioUnitario = servicio.Precio,
                    Subtotal = servicio.Precio * cantidad
                });
            }
            TempData["CartShopping"] = JsonSerializer.Serialize(lista);
            TempData.Keep();
            return PartialView("_DetailFactura", lista);
        }

        [Authorize(Roles = "Encargado")]
        public IActionResult DeleteServicio(int idServicio)
        {
            List<FacturaDetalleDTO> lista = new List<FacturaDetalleDTO>();
            string json = "";
            if (TempData["CartShopping"] != null)
            {
                json = (string)TempData["CartShopping"]!;
                lista = JsonSerializer.Deserialize<List<FacturaDetalleDTO>>(json!)!;
                int idx = lista.FindIndex(p => p.IdServicio == idServicio);
                if (idx >= 0)
                {
                    lista.RemoveAt(idx);
                }
                json = JsonSerializer.Serialize(lista);
                TempData["CartShopping"] = json;
            }
            TempData.Keep();
            return PartialView("_DetailFactura", lista);
        }

        // Cambia la cantidad de una línea (producto o servicio); en 0 la línea se elimina
        [Authorize(Roles = "Encargado")]
        public async Task<IActionResult> CambiarCantidad(int? idProducto, int? idServicio, int cantidad)
        {
            List<FacturaDetalleDTO> lista = new List<FacturaDetalleDTO>();
            if (cantidad < 0)
            {
                TempData.Keep();
                return BadRequest(_textos["CantidadNegativa"].Value);
            }
            if (TempData["CartShopping"] != null)
            {
                string json = (string)TempData["CartShopping"]!;
                lista = JsonSerializer.Deserialize<List<FacturaDetalleDTO>>(json!)!;
            }
            var item = idProducto != null
                ? lista.FirstOrDefault(o => o.IdProducto == idProducto)
                : lista.FirstOrDefault(o => o.IdServicio == idServicio);
            if (item != null)
            {
                if (cantidad == 0)
                {
                    lista.Remove(item);
                }
                else
                {
                    if (item.IdProducto != null)
                    {
                        var producto = await _serviceProducto.FindByIdAsync(item.IdProducto.Value);
                        if (producto == null || cantidad > producto.Stock)
                        {
                            TempData.Keep();
                            return BadRequest(_textos["SinInventario"].Value);
                        }
                    }
                    item.Cantidad = cantidad;
                    item.Subtotal = item.Cantidad * item.PrecioUnitario;
                }
            }
            TempData["CartShopping"] = JsonSerializer.Serialize(lista);
            TempData.Keep();
            return PartialView("_DetailFactura", lista);
        }



// POST: FacturaController/Delete/5
[HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Encargado")]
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
    }
}
