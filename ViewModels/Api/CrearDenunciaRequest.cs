using System.ComponentModel.DataAnnotations;

namespace SistemasDenuncias.ViewModels.Api;

public class CrearDenunciaRequest
{
    [Range(1, int.MaxValue)]
    public int CategoriaId { get; set; }

    [Range(1, int.MaxValue)]
    public int? PrioridadId { get; set; }

    [Required, StringLength(500, MinimumLength = 10)]
    public string Descripcion { get; set; } = string.Empty;

    [Required, StringLength(180, MinimumLength = 5)]
    public string Direccion { get; set; } = string.Empty;

    [StringLength(180)]
    public string? Referencia { get; set; }

    [Range(typeof(decimal), "-90", "90")]
    public decimal? Latitud { get; set; }

    [Range(typeof(decimal), "-180", "180")]
    public decimal? Longitud { get; set; }
}
