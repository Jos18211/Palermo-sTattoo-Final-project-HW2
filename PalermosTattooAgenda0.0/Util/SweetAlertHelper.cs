using System.Text.Json;

namespace PalermosTattooAgenda0.Web.Util
{
    public class SweetAlertHelper
    {
        public static string Mensaje(string titulo, string mensaje, SweetAlertMessageType
        tipoMensaje)
        {
            // Se serializan para que un apóstrofo o una comilla no rompa el script
            return "Swal.fire({ title: " + JsonSerializer.Serialize(titulo) + ",text: " +
            JsonSerializer.Serialize(mensaje) + ",icon: '" + tipoMensaje + "'});";
        }
    }
    public enum SweetAlertMessageType
    {
        success, error, warning, info, question
    }
}
