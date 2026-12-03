namespace SistemasDenuncias.Models;

public class AuditoriaEvento
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public string? RolUsuario { get; set; }
    public string Accion { get; set; } = string.Empty;
    public string Entidad { get; set; } = string.Empty;
    public string? EntidadId { get; set; }
    public string IpHash { get; set; } = string.Empty;
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}
