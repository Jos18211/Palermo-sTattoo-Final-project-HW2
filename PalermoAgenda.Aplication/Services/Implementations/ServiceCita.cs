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
            var choqueCita = citas.FirstOrDefault(c =>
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
        public async Task<List<TimeOnly>> HorasDisponiblesAsync(int idArtista, int idServicio, DateOnly fecha)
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
    }
}
