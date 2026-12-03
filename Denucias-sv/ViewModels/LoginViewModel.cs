using System.ComponentModel.DataAnnotations;
using SistemasDenuncias.Helpers;

namespace SistemasDenuncias.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Escribe tu DUI.")]
    [RegularExpression(@"^\d{8}-\d$", ErrorMessage = "El DUI debe tener el formato 12345678-9.")]
    [StringLength(10)]
    [DuiValido]
    public string Dui { get; set; } = "";

    [Required(ErrorMessage = "Escribe tu contraseña.")]
    [StringLength(72, MinimumLength = 12, ErrorMessage = "La contraseña debe tener entre 12 y 72 caracteres.")]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}
