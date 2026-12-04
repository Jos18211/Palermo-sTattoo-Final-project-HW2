
using System.ComponentModel.DataAnnotations;
namespace PalermosTattooAgenda0.Web.ViewModels
{
    public record ViewModelLogin
    {
        [Display(Name = "Email")]
        [Required(ErrorMessage = "{0} es requerido")]
        [EmailAddress]
        public string User { get; set; } = default!;

        [Display(Name = "Contraseña")]
        [Required(ErrorMessage = "{0} es requerida")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = default!;
    }
}