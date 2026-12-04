using System.Security.Cryptography;
using System.Text;

namespace PalermoAgenda.Application.Util
{
    public static class Seguridad
    {
        // SHA-256 en hexadecimal mayúscula: mismo formato que ya tiene la BD
        public static string HashPassword(string password)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
            return Convert.ToHexString(bytes); // devuelve mayúsculas
        }
    }
}
