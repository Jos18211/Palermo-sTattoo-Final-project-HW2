using AutoMapper;
using Microsoft.EntityFrameworkCore;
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
using PalermoAgenda.Application.Util;

namespace PalermoAgenda.Application.Services.Implementations
{
    public class ServiceUsuario : IServiceUsuario
    {
        private readonly IRepositoryUsuario _repository; private readonly IMapper _mapper;
        public ServiceUsuario(IRepositoryUsuario repository, IMapper mapper)
        {
            _repository = repository;
            _mapper = mapper;
        }
        public async Task<UsuarioDTO> FindByIdAsync(int id)
        {
            var @object = await _repository.FindByIdAsync(id);
            var objectMapped = _mapper.Map<UsuarioDTO>(@object);
            return objectMapped;
        }
        public async Task<ICollection<UsuarioDTO>> FindByNombreRolAsync(string nombre)
        {
            var list = await _repository.FindByNombreRolAsync(nombre);
            var collection = _mapper.Map<ICollection<UsuarioDTO>>(list);
            return collection;
        }

        public async Task<ICollection<UsuarioDTO>> ListAsync()
        {
            //Obtener datos del repositorio
            var list = await _repository.ListAsync();
            //Map List<Artista> a ICollection<ArtistaDTO>
            var collection = _mapper.Map<ICollection<UsuarioDTO>>(list);
            // Return lista
            return collection;
        }

        public async Task<ICollection<UsuarioDTO>> ListEncargadosDisponiblesAsync(int? idArtista)
        {
            // Crear (idArtista = null): solo encargados sin sucursal
            // Modificar: los sin sucursal + los que ya tiene esta sucursal
            var list = await _repository.ListEncargadosDisponiblesAsync(idArtista);
            var collection = _mapper.Map<ICollection<UsuarioDTO>>(list);

            return collection;
        }

        public async Task<UsuarioDTO?> LoginAsync(string email, string password)
        {
            string hash = Seguridad.HashPassword(password);
            var usuario = await _repository.LoginAsync(email.Trim(), hash);
            return usuario == null ? null : _mapper.Map<UsuarioDTO>(usuario);
        }

        public async Task<bool> ExisteEmailAsync(string email)
        {
            return await _repository.ExisteEmailAsync(email);
        }

        public async Task<bool> ExisteIdentificacionAsync(string identificacion)
        {
            return await _repository.ExisteIdentificacionAsync(identificacion);
        }

        // Registro autónomo: el rol siempre es Cliente, nunca viene del formulario
        public async Task<int> RegistrarClienteAsync(UsuarioDTO dto, string password)
        {
            dto.PasswordHash = Seguridad.HashPassword(password); // mismo SHA-256 que el login
            dto.IdRol = 1;              // 1 = Cliente
            dto.IdArtista = null;       // CK_Usuario_EncargadoArtista: solo el encargado tiene artista
            dto.Estado = true;
            dto.FechaRegistro = DateTime.Now;
            var entity = _mapper.Map<Usuario>(dto);
            return await _repository.AddAsync(entity);
        }
       
    }
}

