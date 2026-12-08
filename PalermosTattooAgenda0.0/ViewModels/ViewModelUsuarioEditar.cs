using System.ComponentModel.DataAnnotations;
namespace PalermosTattooAgenda0.Web.ViewModels
{
    // Editar usuario (solo el administrador): los datos de Mi perfil más el estado
    // y, si es encargado, su artista. El rol no se cambia.
    public record ViewModelUsuarioEditar : ViewModelPerfil
    {
        public int IdUsuario { get; set; }

        [Display(Name = "Rol")]
        public int IdRol { get; set; }

        [Display(Name = "Artista")]
        public int? IdArtista { get; set; }

        [Display(Name = "Activo")]
        public bool Estado { get; set; }
    }
}
