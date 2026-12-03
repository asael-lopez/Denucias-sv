using System.ComponentModel.DataAnnotations;

namespace SistemasDenuncias.ViewModels;

public class NegarDenunciaViewModel
{
    [Required(ErrorMessage = "El motivo de la negación es obligatorio.")]
    [MinLength(10, ErrorMessage = "El motivo debe tener al menos 10 caracteres.")]
    [MaxLength(500, ErrorMessage = "El motivo no puede superar 500 caracteres.")]
    public string Motivo { get; set; } = string.Empty;
}
