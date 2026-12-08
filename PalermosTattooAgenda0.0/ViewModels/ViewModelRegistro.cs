using System.ComponentModel.DataAnnotations;
namespace PalermosTattooAgenda0.Web.ViewModels
{
    public record ViewModelRegistro
    {
        [Display(Name = "Identificación")]
        [Required(ErrorMessage = "{0} es requerida")]
        [RegularExpression(@"^\d-\d{4}-\d{4}$", ErrorMessage = "Formato 0-0000-0000")]
        public string Identificacion { get; set; } = default!;

        [Display(Name = "Nombre")]
        [Required(ErrorMessage = "{0} es requerido")]
        [StringLength(100, ErrorMessage = "El campo {0} no puede tener más de {1} caracteres")]
        public string Nombre { get; set; } = default!;

        [Display(Name = "Teléfono")]
        [Required(ErrorMessage = "{0} es requerido")]
        [RegularExpression(@"^\d{4}-?\d{4}$", ErrorMessage = "Formato 8888-8888")]
        public string Telefono { get; set; } = default!;

        [Display(Name = "Email")]
        [Required(ErrorMessage = "{0} es requerido")]
        [EmailAddress(ErrorMessage = "Ingrese un correo electrónico válido.")]
        [StringLength(100, ErrorMessage = "El Email no puede tener más de 100 caracteres.")]
        public string Email { get; set; } = default!;

        [Display(Name = "Dirección")]
        [Required(ErrorMessage = "{0} es requerida")]
        [StringLength(250, ErrorMessage = "La dirección no puede tener más de 250 caracteres.")]
        public string Direccion { get; set; } = default!;

        [Display(Name = "Fecha de nacimiento")]
        [Required(ErrorMessage = "{0} es requerida")]
        [DataType(DataType.Date)]
        public DateOnly? FechaNacimiento { get; set; }

        [Display(Name = "Contraseña")]
        [Required(ErrorMessage = "{0} es requerida")]
        [DataType(DataType.Password)]
        [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).{8,}$",
            ErrorMessage = "La contraseña debe tener al menos 8 caracteres, con letras y números")]
        public string Password { get; set; } = default!;

        [Display(Name = "Confirmar contraseña")]
        [Required(ErrorMessage = "{0} es requerida")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden")]
        public string ConfirmarPassword { get; set; } = default!;
    }
}