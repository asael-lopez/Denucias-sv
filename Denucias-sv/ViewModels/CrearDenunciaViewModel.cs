using System.ComponentModel.DataAnnotations;

namespace SistemasDenuncias.ViewModels;

public class CrearDenunciaViewModel
{
    [Required(ErrorMessage = "Selecciona una categoría.")]
    [StringLength(60)]
    public string Categoria { get; set; } = string.Empty;

    [Required(ErrorMessage = "Describe el problema.")]
    [StringLength(500, ErrorMessage = "La descripción no puede superar 500 caracteres.")]
    public string Descripcion { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe la dirección.")]
    [StringLength(180)]
    public string Direccion { get; set; } = string.Empty;

    [StringLength(300)]
    public string? DireccionAutomatica { get; set; }

    [StringLength(180)]
    public string? Referencia { get; set; }

    [Range(-90, 90)]
    public decimal? Latitud { get; set; }

    [Range(-180, 180)]
    public decimal? Longitud { get; set; }

    public bool CoordenadaAproximada { get; set; } = true;
    public string Prioridad { get; set; } = "Común";
}
