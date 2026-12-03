namespace SistemasDenuncias.Models;

public class Evidencia
{
    public int Id { get; set; }
    public int DenunciaId { get; set; }
    public string NombreArchivo { get; set; } = string.Empty;
    public string RutaArchivo { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long Tamano { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    public Denuncia Denuncia { get; set; } = null!;
}

