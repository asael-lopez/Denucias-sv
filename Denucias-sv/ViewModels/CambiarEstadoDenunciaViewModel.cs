using System.ComponentModel.DataAnnotations;

namespace SistemasDenuncias.ViewModels;

public class CambiarEstadoDenunciaViewModel
{
    [Required]
    [StringLength(30)]
    public string Estado { get; set; } = string.Empty;

    [StringLength(20)]
    public string? Prioridad { get; set; }

    [StringLength(80)]
    public string? Departamento { get; set; }

    [StringLength(500)]
    public string? Resultado { get; set; }
}
