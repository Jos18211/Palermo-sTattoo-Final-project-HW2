using System.ComponentModel.DataAnnotations;
namespace PalermosTattooAgenda0.Web.ViewModels
{
    // Datos que el usuario puede editar de su propio perfil.
    // Email e identificación solo se muestran: identifican la cuenta y no se cambian aquí.
    public record ViewModelPerfil
    {
        [Display(Name = "Identificación")]
        public string? Identificacion { get; set; }

        [Display(Name = "Email")]
        public string? Email { get; set; }

        [Display(Name = "Nombre")]
        [Required(ErrorMessage = "{0} es requerido")]
        [StringLength(100, ErrorMessage = "El campo {0} no puede tener más de {1} caracteres")]
        public string Nombre { get; set; } = default!;

        [Display(Name = "Teléfono")]
        [Required(ErrorMessage = "{0} es requerido")]
        [RegularExpression(@"^\d{4}-?\d{4}$", ErrorMessage = "Formato 8888-8888")]
        public string Telefono { get; set; } = default!;

        [Display(Name = "Dirección")]
        [Required(ErrorMessage = "{0} es requerida")]
        [StringLength(250, ErrorMessage = "La dirección no puede tener más de 250 caracteres.")]
        public string Direccion { get; set; } = default!;

        [Display(Name = "Fecha de nacimiento")]
        [Required(ErrorMessage = "{0} es requerida")]
        [DataType(DataType.Date)]
        public DateOnly? FechaNacimiento { get; set; }
    }
}
