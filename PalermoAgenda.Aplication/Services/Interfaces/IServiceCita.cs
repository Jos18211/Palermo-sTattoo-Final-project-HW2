using PalermoAgenda.Application.DTOs;
using PalermoAgenda.Infraestructure.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PalermoAgenda.Application.Services.Interfaces
{
    public interface IServiceCita
    {
        Task<ICollection<CitaDTO>> ListAsync();
        Task<ICollection<CitaDTO>> ListByEncargadoAsync(int idEncargado);
        Task<ICollection<CitaDTO>> ListByClienteAsync(int idCliente);
        Task<CitaDTO> FindByIdAsync(int id, int idEncargado);
        Task<string?> ValidarAsync(CitaDTO dto);
        Task<List<TimeOnly>> HorasDisponiblesAsync(int idArtista, int idServicio, DateOnly fecha, int idCitaExcluir = 0);
        Task<int> AddAsync(CitaDTO dto);
        Task CancelAsync(int id);
        Task UpdateAsync(int id, CitaDTO dto);
        Task<CitaDTO?> FindDetalleAsync(int id);
        Task<string?> ConfirmarAsync(int id);
        Task<ICollection<EstadoCitaDTO>> ListEstadosAsync();
        int[] EstadosSiguientes(int idEstadoActual);
        bool EsReprogramable(int idEstadoActual);
        Task<string?> CambiarEstadoAsync(int id, int idEstadoNuevo, bool esCliente);
        Task<string?> ReprogramarAsync(int id, DateOnly fecha, TimeOnly horaInicio, bool esCliente);
    }
}
