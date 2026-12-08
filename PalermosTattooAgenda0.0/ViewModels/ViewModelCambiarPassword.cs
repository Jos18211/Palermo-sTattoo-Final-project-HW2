using System.ComponentModel.DataAnnotations;
namespace PalermosTattooAgenda0.Web.ViewModels
{
    public record ViewModelCambiarPassword
    {
        [Display(Name = "Contraseña actual")]
        [Required(ErrorMessage = "{0} es requerida")]
        [DataType(DataType.Password)]
        public string PasswordActual { get; set; } = default!;

        // Misma política que en el registro
        [Display(Name = "Nueva contraseña")]
        [Required(ErrorMessage = "{0} es requerida")]
        [DataType(DataType.Password)]
        [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).{8,}$",
            ErrorMessage = "La contraseña debe tener al menos 8 caracteres, con letras y números")]
        public string PasswordNueva { get; set; } = default!;

        [Display(Name = "Confirmar contraseña")]
        [Required(ErrorMessage = "{0} es requerida")]
        [DataType(DataType.Password)]
        [Compare(nameof(PasswordNueva), ErrorMessage = "Las contraseñas no coinciden")]
        public string ConfirmarPassword { get; set; } = default!;
    }
}
