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
    }
}
