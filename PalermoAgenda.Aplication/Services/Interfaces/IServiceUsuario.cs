using PalermoAgenda.Infraestructure.Models;
using PalermoAgenda.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PalermoAgenda.Application.Services.Interfaces
{
    public interface IServiceUsuario
    {
        Task<ICollection<UsuarioDTO>> ListAsync();
        Task<UsuarioDTO> FindByIdAsync(int id);
        Task<ICollection<UsuarioDTO>> FindByNombreRolAsync(string nombre);
        Task<ICollection<UsuarioDTO>> ListEncargadosDisponiblesAsync(int? idArtista);
        Task<UsuarioDTO?> LoginAsync(string email, string password);
        Task<bool> ExisteEmailAsync(string email);
        Task<bool> ExisteIdentificacionAsync(string identificacion);
        Task<int> RegistrarClienteAsync(UsuarioDTO dto, string password);
        Task ActualizarPerfilAsync(UsuarioDTO dto);
        Task<bool> CambiarPasswordAsync(int idUsuario, string actual, string nueva);
        Task<int> CrearEncargadoAsync(UsuarioDTO dto, string password);
        Task ActualizarUsuarioAsync(UsuarioDTO dto);
    }
}
