using System.ComponentModel.DataAnnotations;

namespace SistemasDenuncias.ViewModels;

public class RecuperacionViewModel
{
    [Required(ErrorMessage = "Escribe tu correo.")]
    [EmailAddress(ErrorMessage = "Escribe un correo válido.")]
    [StringLength(254)]
    public string Correo { get; set; } = "";
}
