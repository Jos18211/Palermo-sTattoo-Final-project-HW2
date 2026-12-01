
using Microsoft.Extensions.Logging;
using PalermoAgenda.Application.Services.Interfaces;
using PalermoAgenda.Application.Util;
using PalermoAgenda.Infraestructure.Repository.Interfaces;
using Microsoft.Extensions.Options;
using PalermoAgenda.Application.Config;

namespace PalermoAgenda.Application.Services.Implementations
{
    public class ServiceRecordatorio : IServiceRecordatorio
    {
        private const int EstadoPendiente = 1;
        private const int EstadoReprogramada = 3;

        private readonly IRepositoryCita _repository;
        private readonly IServiceCorreo _serviceCorreo;
        private readonly IServiceTokenCita _serviceToken;
        private readonly IOptions<AppConfig> _options;
        private readonly ILogger<ServiceRecordatorio> _logger;

        public ServiceRecordatorio(IRepositoryCita repository, IServiceCorreo serviceCorreo,
                                   IServiceTokenCita serviceToken, IOptions<AppConfig> options,
                                   ILogger<ServiceRecordatorio> logger)
        {
            _repository = repository;
            _serviceCorreo = serviceCorreo;
            _serviceToken = serviceToken;
            _options = options;
            _logger = logger;
        }

        public async Task<string> EnviarRecordatoriosAsync()
        {
            // Regla de negocio: se notifica un día antes de la cita
            var manana = DateOnly.FromDateTime(DateTime.Now).AddDays(1);
            var citas = await _repository.ListPorNotificarAsync(manana);
            int enviados = 0;

            foreach (var cita in citas)
            {
                // El botón solo se muestra si la cita falta por confirmar
                string? urlConfirmar = null;
                if (cita.IdEstadoCita == EstadoPendiente || cita.IdEstadoCita == EstadoReprogramada)
                    urlConfirmar = $"{_options.Value.UrlBase}/Cita/Confirmar?token={_serviceToken.Generar(cita.IdCita)}";

                var cuerpo = PlantillaCorreo.DetalleCita(cita, "Recordatorio de su cita", urlConfirmar);
                var enviado = await _serviceCorreo.EnviarAsync(
                    cita.IdClienteNavigation.Email, "Recordatorio de su cita - Palermo's Tattoo", cuerpo);

                // Si falla no se marca: se vuelve a intentar
                if (!enviado) continue;

                var entity = await _repository.FindByIdAsync(cita.IdCita);
                entity.Notificado = true;
                entity.FechaNotificacion = DateTime.Now;
                await _repository.UpdateAsync(entity);
                enviados++;
            }

            var resumen = $"Citas del {manana:dd-MM-yyyy}: {citas.Count}. Enviados: {enviados}. Fallidos: {citas.Count - enviados}.";
            _logger.LogInformation("{Resumen}", resumen);

            // Con la excepción, Hangfire registra el fallo y reintenta solo las no notificadas
            if (enviados < citas.Count)
                throw new InvalidOperationException(resumen);

            return resumen;
        }
    }
}
