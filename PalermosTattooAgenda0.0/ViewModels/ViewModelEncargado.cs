using System.ComponentModel.DataAnnotations;
namespace PalermosTattooAgenda0.Web.ViewModels
{
    // Crear encargado (solo el administrador): los mismos datos y validaciones del registro
    // más el artista, obligatorio para el rol Encargado (CK_Usuario_EncargadoArtista)
    public record ViewModelEncargado : ViewModelRegistro
    {
        [Display(Name = "Artista")]
        [Required(ErrorMessage = "Seleccione un artista")]
        public int? IdArtista { get; set; }
    }
}
