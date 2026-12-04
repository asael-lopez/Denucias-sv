namespace SistemasDenuncias.Models;

public class EvidenciaDenuncia
{
    public int Id { get; set; }
    public int DenunciaId { get; set; }
    public string NombreOriginal { get; set; } = string.Empty;
    public string NombreAlmacenado { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long TamanoBytes { get; set; }
    public string HashSha256 { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;

    public Denuncia? Denuncia { get; set; }
}
