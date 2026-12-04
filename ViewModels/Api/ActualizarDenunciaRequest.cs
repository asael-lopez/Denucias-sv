using System.ComponentModel.DataAnnotations;

namespace SistemasDenuncias.ViewModels.Api;

public class ActualizarDenunciaRequest
{
    [Range(1, int.MaxValue)]
    public int EstadoId { get; set; }

    [Range(1, int.MaxValue)]
    public int PrioridadId { get; set; }

    [Range(1, int.MaxValue)]
    public int? DepartamentoId { get; set; }

    [StringLength(500)]
    public string? Resultado { get; set; }

    [StringLength(300)]
    public string? Comentario { get; set; }
}
