using PalermoAgenda.Infraestructure.Models;
using System.Globalization;
using System.Net;

namespace PalermoAgenda.Application.Util
{
    // HTML de los correos de citas: lo usan el recordatorio y, después, el correo de la reserva
    public static class PlantillaCorreo
    {
        // La tarea corre sin navegador: la cultura se indica explícitamente
        private static readonly CultureInfo Cultura = new("es-CR");

        public static string DetalleCita(Cita cita, string titulo, string? urlConfirmar = null)
        {
            var cliente = cita.IdClienteNavigation;
            var artista = cita.IdArtistaNavigation;
            var servicio = cita.IdServicioNavigation;
            var precio = "₡" + servicio.Precio.ToString("N2", CultureInfo.InvariantCulture);

            var filas =
                Fila("Reserva", $"#{cita.IdCita}") +
                Fila("Estado", cita.IdEstadoCitaNavigation.Nombre) +
                Fila("Fecha", cita.Fecha.ToString("dddd d 'de' MMMM 'de' yyyy", Cultura)) +
                Fila("Horario", $"{cita.HoraInicio:HH\\:mm} - {cita.HoraFin:HH\\:mm}") +
                Fila("Servicio", servicio.Nombre) +
                Fila("Duración", $"{servicio.DuracionMinutos} minutos") +
                Fila("Precio", $"{precio} + IVA") +
                Fila("Artista", artista.Nombre) +
                Fila("Teléfono", artista.Telefono) +
                Fila("Dirección", artista.Direccion) +
                Fila("Zona del cuerpo", cita.ZonaCuerpo) +
                Fila("Alergias", cita.TieneAlergias ? cita.DetalleAlergias : "No") +
                Fila("Referencia", cita.ReferenciaDiseno);

            var boton = urlConfirmar == null ? "" : $"""
                <p style="text-align:center">
                  <a href="{WebUtility.HtmlEncode(urlConfirmar)}"
                     style="background:#198754;color:#fff;padding:12px 24px;text-decoration:none;border-radius:6px">
                    Confirmar mi cita
                  </a>
                </p>
                """;

            return $"""
                <div style="font-family:Arial,sans-serif;max-width:600px;margin:auto">
                  <h2>{WebUtility.HtmlEncode(titulo)}</h2>
                  <p>Hola {WebUtility.HtmlEncode(cliente.Nombre)}, este es el detalle de su cita:</p>
                  <table style="width:100%;border-collapse:collapse">{filas}</table>
                  {boton}
                  <p>Palermo's Tattoo</p>
                </div>
                """;
        }

        // Los datos opcionales vacíos no se muestran
        private static string Fila(string etiqueta, string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return "";

            return $"""
                <tr>
                  <td style="padding:8px;border-bottom:1px solid #ddd"><b>{WebUtility.HtmlEncode(etiqueta)}</b></td>
                  <td style="padding:8px;border-bottom:1px solid #ddd">{WebUtility.HtmlEncode(valor)}</td>
                </tr>
                """;
        }
    }
}