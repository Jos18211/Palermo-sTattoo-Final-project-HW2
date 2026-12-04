using PalermoAgenda.Infraestructure.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PalermoAgenda.Application.DTOs
{
    public record UsuarioDTO
    {
        [Display(Name = "Identificador del usuario")]
        public int IdUsuario { get; set; }
        public string Identificacion { get; set; } = null!;
        [Display(Name = "Nombre")]
        public string Nombre { get; set; } = null!;
        [Display(Name = "Teléfono")]
        public string Telefono { get; set; } = null!;
        [Display(Name = "Email")]
        public string Email { get; set; } = null!;
        [Display(Name = "Dirección")]
        public string Direccion { get; set; } = null!;
        [Display(Name = "Fecha de nacimiento")]
        public DateOnly FechaNacimiento { get; set; }
        public string PasswordHash { get; set; } = null!;
        [Display(Name = "Rol")]
        public int IdRol { get; set; }
        public int? IdArtista { get; set; }
        public bool Estado { get; set; }
        public DateTime FechaRegistro { get; set; }
        public virtual RolDTO IdRolNavigation { get; set; } = null!;
        public virtual ArtistaDTO? IdArtistaNavigation { get; set; }
        public virtual List<FacturaDTO> Factura { get; set; } = null!;
    }
}
