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

        // Mi perfil: solo se cambian los datos personales.
        // Email, identificación, rol, artista y contraseña no se tocan aquí.
        public async Task ActualizarPerfilAsync(UsuarioDTO dto)
        {
            var entity = await _repository.FindByIdAsync(dto.IdUsuario); // FindAsync: la entidad queda rastreada
            entity.Nombre = dto.Nombre;
            entity.Telefono = dto.Telefono;
            entity.Direccion = dto.Direccion;
            entity.FechaNacimiento = dto.FechaNacimiento;
            await _repository.UpdateAsync();
        }

        // Devuelve false si la contraseña actual no coincide
        public async Task<bool> CambiarPasswordAsync(int idUsuario, string actual, string nueva)
        {
            var entity = await _repository.FindByIdAsync(idUsuario);
            if (entity == null || entity.PasswordHash != Seguridad.HashPassword(actual))
                return false;
            entity.PasswordHash = Seguridad.HashPassword(nueva);
            await _repository.UpdateAsync();
            return true;
        }

        // Solo el administrador: crea un encargado (rol 2) asignado a un artista
        public async Task<int> CrearEncargadoAsync(UsuarioDTO dto, string password)
        {
            dto.PasswordHash = Seguridad.HashPassword(password);
            dto.IdRol = 2;              // 2 = Encargado
            dto.Estado = true;          // CK_Usuario_EncargadoArtista: IdArtista es obligatorio
            dto.FechaRegistro = DateTime.Now;
            var entity = _mapper.Map<Usuario>(dto);
            return await _repository.AddAsync(entity);
        }

        // Solo el administrador: datos personales, estado y, si es encargado, su artista.
        // El rol, el email, la identificación y la contraseña no se cambian aquí.
        public async Task ActualizarUsuarioAsync(UsuarioDTO dto)
        {
            var entity = await _repository.FindByIdAsync(dto.IdUsuario);
            entity.Nombre = dto.Nombre;
            entity.Telefono = dto.Telefono;
            entity.Direccion = dto.Direccion;
            entity.FechaNacimiento = dto.FechaNacimiento;
            entity.Estado = dto.Estado;
            // El administrador es único: su rol no cambia y nadie pasa a ser administrador.
            // Entre Cliente (1) y Encargado (2) sí se puede cambiar.
            if (entity.IdRol != 3 && (dto.IdRol == 1 || dto.IdRol == 2))
                entity.IdRol = dto.IdRol;
            if (entity.IdRol == 2 && dto.IdArtista != null)
                entity.IdArtista = dto.IdArtista;
            else if (entity.IdRol == 1)
                entity.IdArtista = null;      // un cliente no pertenece a ningún artista
            await _repository.UpdateAsync();
        }

    }
}

