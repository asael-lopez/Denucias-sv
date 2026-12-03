using System.ComponentModel.DataAnnotations;
using SistemasDenuncias.Helpers;

namespace SistemasDenuncias.ViewModels;

public class CrearAdministradorViewModel
{
    [Required(ErrorMessage = "Escribe el nombre completo.")]
    [StringLength(120, MinimumLength = 3)]
    public string Nombre { get; set; } = "";

    [Required(ErrorMessage = "Escribe el DUI.")]
    [RegularExpression(@"^\d{8}-\d$", ErrorMessage = "El DUI debe tener el formato 12345678-9.")]
    [StringLength(10)]
    [DuiValido]
    public string Dui { get; set; } = "";

    [Required(ErrorMessage = "Escribe una contraseña.")]
    [StringLength(72, MinimumLength = 12)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Selecciona un área.")]
    [StringLength(60)]
    public string Categoria { get; set; } = "";
}
