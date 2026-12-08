using PalermoAgenda.Application.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PalermosTattooAgenda0.Web.Util
{
    // Comprobante de la factura en PDF (QuestPDF).
    // Recibe los datos ya consultados y los textos ya traducidos: aquí solo se arma el documento.
    public class ComprobanteFacturaPdf : IDocument
    {
        private const string Naranja = "#f47a20";
        private const string GrisOscuro = "#212529";

        private readonly FacturaDTO _factura;
        private readonly string? _encargado;
        private readonly Func<string, string> _t; // clave -> texto en el idioma activo
        private readonly string? _rutaLogo;       // wwwroot/images/logo.png, si existe
        private readonly string? _rutaMarcaAgua;  // wwwroot/images/logo-marca-agua.png, si existe

        public ComprobanteFacturaPdf(FacturaDTO factura, string? encargado, Func<string, string> textos,
                                     string? rutaLogo = null, string? rutaMarcaAgua = null)
        {
            _rutaMarcaAgua = rutaMarcaAgua != null && File.Exists(rutaMarcaAgua) ? rutaMarcaAgua : null;
            _factura = factura;
            _encargado = encargado;
            _t = textos;
            _rutaLogo = rutaLogo != null && File.Exists(rutaLogo) ? rutaLogo : null;
        }

        private static string Colones(decimal? monto) => "₡" + (monto ?? 0).ToString("N2");

        public DocumentMetadata GetMetadata() => new DocumentMetadata
        {
            Title = $"{_t("Factura")} #{_factura.IdFactura}",
            Author = "Palermo's Tattoo"
        };

        public void Compose(IDocumentContainer container)
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(40);
                // Fuente incluida en QuestPDF (Lato): no depende de las fuentes instaladas en el servidor
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(GrisOscuro));

                // Marca de agua detrás del contenido: el logo del estudio (PNG ya tenue y transparente).
                // Si no está la imagen, el nombre del estudio en diagonal.
                if (_rutaMarcaAgua != null)
                    page.Background().AlignCenter().AlignMiddle().Width(380).Image(_rutaMarcaAgua).FitWidth();
                else
                    page.Background().AlignCenter().AlignMiddle().Rotate(-35)
                        .Text("PALERMO'S TATTOO").FontSize(70).Bold().FontColor("#FCE6D6");

                page.Header().Element(Encabezado);
                page.Content().PaddingVertical(15).Element(Contenido);
                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span(_t("GraciasPreferencia")).Italic().FontColor(Colors.Grey.Darken1);
                });
            });
        }

        private void Encabezado(IContainer container)
        {
            container.Row(row =>
            {
                if (_rutaLogo != null)
                    row.ConstantItem(70).PaddingRight(10).Image(_rutaLogo).FitArea();
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("PALERMO'S TATTOO").FontSize(22).Bold().FontColor(Naranja);
                    col.Item().Text(_factura.IdArtistaNavigation?.Nombre ?? "").SemiBold();
                    col.Item().Text(_factura.IdArtistaNavigation?.Direccion ?? "").FontSize(9);
                    col.Item().Text($"{_factura.IdArtistaNavigation?.Telefono}  ·  {_factura.IdArtistaNavigation?.Email}").FontSize(9);
                });
                row.ConstantItem(180).AlignRight().Column(col =>
                {
                    col.Item().AlignRight().Text($"{_t("Factura")} #{_factura.IdFactura}").FontSize(16).Bold();
                    col.Item().AlignRight().Text(_factura.Estado == "Proforma" ? _t("Proforma") : _t("Facturado"))
                        .FontColor(_factura.Estado == "Proforma" ? Colors.Orange.Darken2 : Colors.Green.Darken2).SemiBold();
                    col.Item().AlignRight().Text($"{_t("Emitida")}: {_factura.FechaFactura.ToString(_t("FormatoFecha"))}").FontSize(9);
                    if (_factura.IdCita != null)
                        col.Item().AlignRight().Text($"{_t("Reserva")} #{_factura.IdCita}").FontSize(9);
                });
            });
        }

        private void Contenido(IContainer container)
        {
            container.Column(col =>
            {
                col.Spacing(12);
                col.Item().LineHorizontal(1.5f).LineColor(Naranja);

                // Cliente y encargado
                col.Item().Row(row =>
                {
                    row.RelativeItem().Element(c => Bloque(c, _t("Cliente"), new[]
                    {
                        _factura.IdClienteNavigation?.Nombre ?? "",
                        $"{_t("Identificacion")}: {_factura.IdClienteNavigation?.Identificacion}",
                        _factura.IdClienteNavigation?.Email ?? "",
                        _factura.IdClienteNavigation?.Telefono ?? ""
                    }));
                    row.ConstantItem(20);
                    row.RelativeItem().Element(c => Bloque(c, _t("Encargado"), new[]
                    {
                        _encargado ?? "-",
                        $"{_t("Artista")}: {_factura.IdArtistaNavigation?.Nombre}"
                    }));
                });

                // Detalle
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(5);
                        c.RelativeColumn(1.2f);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                    });
                    table.Header(h =>
                    {
                        h.Cell().Element(CeldaTitulo).Text(_t("ProductoServicio"));
                        h.Cell().Element(CeldaTitulo).AlignRight().Text(_t("Cantidad"));
                        h.Cell().Element(CeldaTitulo).AlignRight().Text(_t("Precio"));
                        h.Cell().Element(CeldaTitulo).AlignRight().Text(_t("Subtotal"));
                    });
                    foreach (var d in _factura.FacturaDetalle ?? new List<FacturaDetalleDTO>())
                    {
                        var esServicio = d.IdServicio != null;
                        var nombre = d.IdProductoNavigation?.Nombre ?? d.IdServicioNavigation?.Nombre ?? "";
                        table.Cell().Element(Celda).Text(t =>
                        {
                            t.Span(nombre);
                            t.Span(esServicio ? $"  ({_t("Servicio")})" : $"  ({_t("Producto")})").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                        table.Cell().Element(Celda).AlignRight().Text(d.Cantidad.ToString());
                        table.Cell().Element(Celda).AlignRight().Text(Colones(d.PrecioUnitario));
                        table.Cell().Element(Celda).AlignRight().Text(Colones(d.Subtotal));
                    }
                });

                // Totales y pago
                col.Item().Row(row =>
                {
                    row.RelativeItem().Element(c => Bloque(c, _t("Pago"),
                        string.IsNullOrEmpty(_factura.MetodoPago)
                            ? new[] { _t("SinPago") }
                            : new[]
                            {
                                $"{_t("MetodoPago")}: {_t(_factura.MetodoPago)}",
                                $"{_t("MontoRecibido")}: {Colones(_factura.MontoRecibido)}",
                                $"{_t("Vuelto")}: {Colones(_factura.Vuelto)}"
                            }));
                    row.ConstantItem(20);
                    row.RelativeItem().Column(t =>
                    {
                        t.Item().Element(c => LineaTotal(c, _t("Subtotal"), Colones(_factura.Subtotal), false));
                        t.Item().Element(c => LineaTotal(c, $"{_t("IVA")} {_factura.PorcentajeImpuesto:0.##}%", Colones(_factura.MontoImpuesto), false));
                        t.Item().Element(c => LineaTotal(c, _t("Total"), Colones(_factura.Total), true));
                    });
                });
            });
        }

        private static void Bloque(IContainer container, string titulo, IEnumerable<string> lineas)
        {
            container.Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(col =>
            {
                col.Item().Text(titulo.ToUpper()).FontSize(9).Bold().FontColor(Naranja);
                foreach (var l in lineas)
                    col.Item().Text(l);
            });
        }

        private static void LineaTotal(IContainer container, string etiqueta, string valor, bool destacado)
        {
            container.BorderTop(destacado ? 1.5f : 0).BorderColor(Naranja).PaddingVertical(3).Row(row =>
            {
                var e = row.RelativeItem().AlignRight().Text(etiqueta);
                var v = row.ConstantItem(110).AlignRight().Text(valor);
                if (destacado)
                {
                    e.FontSize(13).Bold();
                    v.FontSize(13).Bold().FontColor(Naranja);
                }
            });
        }

        private static IContainer CeldaTitulo(IContainer container) =>
            container.Background(GrisOscuro).PaddingVertical(5).PaddingHorizontal(6)
                     .DefaultTextStyle(x => x.FontColor(Colors.White).SemiBold());

        private static IContainer Celda(IContainer container) =>
            container.BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingVertical(4).PaddingHorizontal(6);
    }
}
