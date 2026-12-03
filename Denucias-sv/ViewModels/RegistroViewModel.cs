using System.ComponentModel.DataAnnotations;
using SistemasDenuncias.Helpers;

namespace SistemasDenuncias.ViewModels;

public class RegistroViewModel
{
    [Required(ErrorMessage = "Escribe tu nombre completo.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 120 caracteres.")]
    public string NombreCompleto { get; set; } = "";

    [Required(ErrorMessage = "Escribe tu DUI.")]
    [RegularExpression(@"^\d{8}-\d$", ErrorMessage = "El DUI debe tener el formato 12345678-9.")]
    [StringLength(10)]
    [DuiValido]
    public string Dui { get; set; } = "";

    [Required(ErrorMessage = "Escribe tu correo.")]
    [EmailAddress(ErrorMessage = "Escribe un correo válido.")]
    [StringLength(254)]
    public string Correo { get; set; } = "";

    [Required(ErrorMessage = "Escribe una contraseña.")]
    [StringLength(72, MinimumLength = 12, ErrorMessage = "La contraseña debe tener entre 12 y 72 caracteres.")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Debes aceptar los términos y condiciones.")]
    public bool AceptaTerminos { get; set; }
}
