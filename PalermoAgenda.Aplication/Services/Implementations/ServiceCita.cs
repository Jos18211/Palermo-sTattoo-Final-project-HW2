using AutoMapper;
using Microsoft.Extensions.Localization;
using PalermoAgenda.Application.Resources;
using PalermoAgenda.Application.DTOs;
using PalermoAgenda.Application.Services.Interfaces;
using PalermoAgenda.Infraestructure.Models;
using PalermoAgenda.Infraestructure.Repository.Implementations;
using PalermoAgenda.Infraestructure.Repository.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PalermoAgenda.Application.Services.Implementations
{
    public class ServiceCita : IServiceCita
    {
        private readonly IRepositoryCita _repository;
        private readonly IMapper _mapper;
        private readonly IStringLocalizer<TextosAgenda> _textos;
        private readonly IRepositoryBloqueo _repositoryBloqueo;
        private readonly IRepositoryHorario _repositoryHorario;
        private readonly IRepositoryServicio _repositoryServicio;

        private const int EstadoConfirmada = 2;
        private const int EstadoReprogramada = 3;

        // Estado con el que nace toda cita (tabla EstadoCita)
        private const int EstadoPendiente = 1;
        private const int EstadoCompletada = 4;
        private const int EstadoCancelada = 5;
        private const int EstadoNoAsistio = 6;
        private const int EstadoEnProceso = 7;   // script 06_PalermosTattoo_EstadoEnProceso.sql

        // Ciclo de vida de la cita: desde cada estado, a cuáles se puede pasar.
        // Completada, Cancelada y No asistió son finales (no aparecen como llave).
        // Reprogramada no está como destino: a ese estado solo se llega con ReprogramarAsync.
        private static readonly Dictionary<int, int[]> Transiciones = new()
        {
            [EstadoPendiente]    = new[] { EstadoConfirmada, EstadoCancelada },
            [EstadoConfirmada]   = new[] { EstadoEnProceso, EstadoNoAsistio, EstadoCancelada },
            [EstadoReprogramada] = new[] { EstadoConfirmada, EstadoEnProceso, EstadoNoAsistio, EstadoCancelada },
            [EstadoEnProceso]    = new[] { EstadoCompletada }
        };

        // Regla del negocio: el cliente cancela o reprograma con al menos 24 horas de anticipación
        private const int HorasAnticipacionCliente = 24;
        // El encargado cancela hasta 10 minutos antes de la cita
        private const int MinutosAnticipacionEncargado = 10;
        public ServiceCita(IRepositoryCita repository, IRepositoryBloqueo repositoryBloqueo,IRepositoryHorario repositoryHorario,IRepositoryServicio repositoryServicio ,IMapper mapper, IStringLocalizer<TextosAgenda> textos)
        {
            _repository = repository;
            _repositoryBloqueo = repositoryBloqueo;
            _repositoryHorario = repositoryHorario;
            _repositoryServicio = repositoryServicio;
            _mapper = mapper;
            _textos = textos;
        }
        public async Task<ICollection<CitaDTO>> ListAsync()
        {
            var list = await _repository.ListAsync();
            var collection = _mapper.Map<ICollection<CitaDTO>>(list);
            return collection;
        }
        public async Task<ICollection<CitaDTO>> ListByClienteAsync(int idCliente)
        {
            var list = await _repository.ListByClienteAsync(idCliente);
            var collection = _mapper.Map<ICollection<CitaDTO>>(list);
            return collection;
        }
        public async Task<CitaDTO> FindByIdAsync(int id, int idEncargado)
        {
            var @object = await _repository.FindByIdAsync(id, idEncargado);
            var objectMapped = _mapper.Map<CitaDTO>(@object);
            return objectMapped;
        }

        public async Task<ICollection<CitaDTO>> ListByEncargadoAsync(int idEncargado)
        {
            var list = await _repository.ListByEncargadoAsync(idEncargado);
            var collection = _mapper.Map<ICollection<CitaDTO>>(list);
            return collection;
        }
        public async Task<string?> ValidarAsync(CitaDTO dto)
        {
            // 0. El servicio debe existir, estar activo y ser de esta sucursal


            var servicio = await _repositoryServicio.FindByIdAsync(dto.IdServicio);
            if (servicio == null || !servicio.Estado)
                return _textos["ServicioNoDisponible"].Value;

            if (!servicio.IdArtista.Any(a => a.IdArtista == dto.IdArtista))
                return _textos["ServicioNoOfrecido"].Value;


            dto.HoraFin = dto.HoraInicio.AddMinutes(servicio.DuracionMinutos);

            // 1. Fecha vigente y rango de horas válido
            var error = ValidacionAgenda.ValidarFechaYRango(_textos, dto.Fecha, dto.HoraInicio, dto.HoraFin);
            if (error != null) return error;

            // 2. La cita debe caber completa dentro de un horario de la sucursal ese día
            var horarios = await _repositoryHorario.ListByArtistaFechaAsync(dto.IdArtista, dto.Fecha);
            if (!horarios.Any())
                return _textos["SinHorario"].Value;

            bool cabe = horarios.Any(h => h.HoraInicio <= dto.HoraInicio && dto.HoraFin <= h.HoraFin);
            if (!cabe)
                return _textos["DentroHorario",
                       string.Join(", ", horarios.Select(h => ValidacionAgenda.Rango(_textos, h.HoraInicio, h.HoraFin)))].Value;


            // 3. Sobreposición con otra cita (misma sucursal y fecha; las canceladas no cuentan)
            var citas = await _repository.ListByArtistaFechaAsync(dto.IdArtista, dto.Fecha);
            // (al reprogramar, la cita no choca consigo misma: IdCita es 0 en una cita nueva)
            var choqueCita = citas.FirstOrDefault(c => c.IdCita != dto.IdCita &&
                ValidacionAgenda.SeSobreponen(dto.HoraInicio, dto.HoraFin, c.HoraInicio, c.HoraFin));
            if (choqueCita != null)
                return _textos["SobreposicionCitas", ValidacionAgenda.Rango(_textos, choqueCita.HoraInicio, choqueCita.HoraFin)].Value;


            // 4. Sobreposición Cita con bloqueo (misma sucursal y fecha)
            var bloqueos = await _repositoryBloqueo.ListByArtistaFechaAsync(dto.IdArtista, dto.Fecha);
            foreach (var b in bloqueos)
            {
                var (inicio, fin) = ValidacionAgenda.RangoBloqueo(b.TodoElDia, b.HoraInicio, b.HoraFin);
                if (ValidacionAgenda.SeSobreponen(dto.HoraInicio, dto.HoraFin, inicio, fin))
                {
                    var detalle = b.TodoElDia ? _textos["UnBloqueoTodoElDia"].Value : _textos["UnBloqueoDe", ValidacionAgenda.Rango(_textos, inicio, fin)].Value;
                    return _textos["SobreposicionHorarioBloqueo", detalle].Value;
                }
            }
            if (dto.TieneAlergias && string.IsNullOrWhiteSpace(dto.DetalleAlergias))
                return _textos["IndiqueAlergias"].Value;

            return null;
        }
        // Horas de inicio disponibles para reservar un servicio con un artista en una fecha.
        // Se prueba cada inicio (cada 30 min) dentro de los horarios del día con las MISMAS reglas
        // de ValidarAsync: cabe en el horario, no choca con otra cita ni con un bloqueo.
        public async Task<List<TimeOnly>> HorasDisponiblesAsync(int idArtista, int idServicio, DateOnly fecha, int idCitaExcluir = 0)
        {
            var disponibles = new List<TimeOnly>();
            var servicio = await _repositoryServicio.FindByIdAsync(idServicio);
            if (servicio == null || !servicio.Estado)
                return disponibles;

            var horarios = await _repositoryHorario.ListByArtistaFechaAsync(idArtista, fecha);
            foreach (var h in horarios.OrderBy(h => h.HoraInicio))
            {
                for (var inicio = h.HoraInicio;
                     inicio.AddMinutes(servicio.DuracionMinutos) <= h.HoraFin && inicio >= h.HoraInicio;
                     inicio = inicio.AddMinutes(30))
                {
                    var prueba = new CitaDTO
                    {
                        IdCita = idCitaExcluir,   // al reprogramar, su propio espacio queda libre
                        IdArtista = idArtista,
                        IdServicio = idServicio,
                        Fecha = fecha,
                        HoraInicio = inicio
                    };
                    if (await ValidarAsync(prueba) == null && !disponibles.Contains(inicio))
                        disponibles.Add(inicio);
                }
            }
            return disponibles.OrderBy(x => x).ToList();
        }

        public async Task<int> AddAsync(CitaDTO dto)
        {
            var entity = _mapper.Map<Cita>(dto);
            // Datos que pone el sistema, no el formulario
            entity.FechaCreacion = DateTime.Now;
            entity.IdEstadoCita = EstadoPendiente;
            // CK_Cita_Alergias: sin alergias, el detalle debe ir en NULL
            if (!entity.TieneAlergias)
                entity.DetalleAlergias = null;

            // Factura proforma de la cita: cliente, sucursal y el servicio con su cantidad.
            // Al asignarla a entity.Factura, EF la guarda junto con la cita en el mismo SaveChanges
            var servicio = await _repositoryServicio.FindByIdAsync(dto.IdServicio);
            int cantidad = 1;
            decimal subtotal = servicio!.Precio * cantidad;
            decimal impuesto = subtotal * 13 / 100;
            entity.Factura = new Factura
            {
                IdCliente = entity.IdCliente,
                IdArtista = entity.IdArtista,
                FechaFactura = DateTime.Now,
                Estado = "Proforma",
                Subtotal = subtotal,
                PorcentajeImpuesto = 13,
                MontoImpuesto = impuesto,
                Total = subtotal + impuesto
            };
            entity.Factura.FacturaDetalle.Add(new FacturaDetalle
            {
                IdServicio = servicio.IdServicio,
                Cantidad = cantidad,
                PrecioUnitario = servicio.Precio,
                Subtotal = subtotal
            });

            return await _repository.AddAsync(entity);
        }
        public async Task CancelAsync(int id)
        {
            await _repository.CancelAsync(id);
        }
        public async Task UpdateAsync(int id, CitaDTO dto)
        {
            //Obtenga el modelo original a actualizar
            var @object = await _repository.FindByIdAsync(id);
            //       source, destination
            var entity = _mapper.Map(dto, @object!);


            await _repository.UpdateAsync(entity);
        }


        public async Task<CitaDTO?> FindDetalleAsync(int id)
        {
            var @object = await _repository.FindDetalleAsync(id);
            return _mapper.Map<CitaDTO?>(@object);
        }

        // Devuelve null si se confirmó, o el motivo por el que no se pudo
        public async Task<string?> ConfirmarAsync(int id)
        {
            var entity = await _repository.FindByIdAsync(id);
            if (entity == null)
                return _textos["ReservaNoExiste"].Value;

            if (entity.IdEstadoCita == EstadoConfirmada)
                return _textos["YaConfirmada"].Value;

            if (entity.IdEstadoCita != EstadoPendiente && entity.IdEstadoCita != EstadoReprogramada)
                return _textos["NoConfirmable"].Value;

            if (entity.Fecha.ToDateTime(entity.HoraInicio) <= DateTime.Now)
                return _textos["ReservaPasada"].Value;

            entity.IdEstadoCita = EstadoConfirmada;
            await _repository.UpdateAsync(entity);
            return null;
        }
    
        /*********************************************************************/
        // Ciclo de vida de la cita: cambio de estado, cancelación y reprogramación
        /*********************************************************************/
        public async Task<ICollection<EstadoCitaDTO>> ListEstadosAsync()
        {
            var list = await _repository.ListEstadosAsync();
            return _mapper.Map<ICollection<EstadoCitaDTO>>(list);
        }

        public int[] EstadosSiguientes(int idEstadoActual)
            => Transiciones.TryGetValue(idEstadoActual, out var siguientes) ? siguientes : Array.Empty<int>();

        // Solo se cambia la fecha u hora de una cita que todavía no se ha atendido
        public bool EsReprogramable(int idEstadoActual)
            => idEstadoActual == EstadoPendiente || idEstadoActual == EstadoConfirmada || idEstadoActual == EstadoReprogramada;

        // El cliente cancela o reprograma solo con 24 h de anticipación
        private string? ValidarPlazoCliente(Cita entity)
        {
            if (entity.Fecha.ToDateTime(entity.HoraInicio) < DateTime.Now.AddHours(HorasAnticipacionCliente))
                return _textos["Plazo24Horas", HorasAnticipacionCliente].Value;
            return null;
        }

        // Devuelve null si se cambió, o el motivo por el que no se pudo
        public async Task<string?> CambiarEstadoAsync(int id, int idEstadoNuevo, bool esCliente)
        {
            var entity = await _repository.FindByIdAsync(id);
            if (entity == null)
                return _textos["ReservaNoExiste"].Value;

            if (!EstadosSiguientes(entity.IdEstadoCita).Contains(idEstadoNuevo))
                return _textos["CambioNoPermitido"].Value;

            if (esCliente)
            {
                // El cliente solo puede cancelar (confirmar y atender es del estudio)
                if (idEstadoNuevo != EstadoCancelada)
                    return _textos["CambioNoPermitido"].Value;
                var plazo = ValidarPlazoCliente(entity);
                if (plazo != null) return plazo;
            }

            var hoy = DateOnly.FromDateTime(DateTime.Today);
            var inicio = entity.Fecha.ToDateTime(entity.HoraInicio);
            if (!esCliente && idEstadoNuevo == EstadoCancelada
                && inicio < DateTime.Now.AddMinutes(MinutosAnticipacionEncargado))
                return _textos["Plazo10Minutos", MinutosAnticipacionEncargado].Value;
            // La sesión solo se atiende el día de la cita
            if (idEstadoNuevo == EstadoEnProceso && entity.Fecha != hoy)
                return _textos["SoloDiaCita"].Value;
            // "No asistió" solo cuando ya pasó la hora de inicio
            if (idEstadoNuevo == EstadoNoAsistio && inicio > DateTime.Now)
                return _textos["AunNoInicia"].Value;
            // Confirmar una cita que ya pasó no tiene sentido (igual que ConfirmarAsync)
            if (idEstadoNuevo == EstadoConfirmada && inicio <= DateTime.Now)
                return _textos["ReservaPasada"].Value;

            entity.IdEstadoCita = idEstadoNuevo;
            await _repository.UpdateAsync(entity);
            return null;
        }

        // Cambia fecha y hora con las MISMAS reglas de la reserva (ValidarAsync) y deja la cita Reprogramada
        public async Task<string?> ReprogramarAsync(int id, DateOnly fecha, TimeOnly horaInicio, bool esCliente)
        {
            var entity = await _repository.FindByIdAsync(id);
            if (entity == null)
                return _textos["ReservaNoExiste"].Value;

            if (!EsReprogramable(entity.IdEstadoCita))
                return _textos["NoReprogramable"].Value;

            if (esCliente)
            {
                var plazo = ValidarPlazoCliente(entity);
                if (plazo != null) return plazo;
            }

            if (entity.Fecha == fecha && entity.HoraInicio == horaInicio)
                return _textos["MismaFechaHora"].Value;

            var prueba = new CitaDTO
            {
                IdCita = entity.IdCita,
                IdArtista = entity.IdArtista,
                IdServicio = entity.IdServicio,
                Fecha = fecha,
                HoraInicio = horaInicio,
                TieneAlergias = entity.TieneAlergias,
                DetalleAlergias = entity.DetalleAlergias
            };
            var error = await ValidarAsync(prueba);   // también calcula HoraFin según la duración
            if (error != null) return error;

            entity.Fecha = fecha;
            entity.HoraInicio = horaInicio;
            entity.HoraFin = prueba.HoraFin;
            entity.IdEstadoCita = EstadoReprogramada;
            entity.Notificado = false;   // la tarea programada debe recordarle la nueva fecha
            await _repository.UpdateAsync(entity);
            return null;
        }
    }
}
