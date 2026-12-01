using Microsoft.AspNetCore.DataProtection;
using PalermoAgenda.Application.Services.Interfaces;
using System.Security.Cryptography;

namespace PalermoAgenda.Application.Services.Implementations
{
    public class ServiceTokenCita : IServiceTokenCita
    {
        private readonly IDataProtector _protector;

        public ServiceTokenCita(IDataProtectionProvider provider)
        {
            // El propósito aísla estos tokens de otros usos de Data Protection
            _protector = provider.CreateProtector("ConfirmacionCita");
        }

        public string Generar(int idCita) => _protector.Protect(idCita.ToString());

        // Devuelve null si el token falta, fue alterado o no es nuestro
        public int? Leer(string? token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;

            try
            {
                return int.TryParse(_protector.Unprotect(token), out var id) ? id : null;
            }
            catch (CryptographicException)
            {
                return null;
            }
        }
    }
}