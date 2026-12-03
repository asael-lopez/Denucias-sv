namespace SistemasDenuncias.Models;

public class HistorialEstado
{
    public int Id { get; set; }
    public int DenunciaId { get; set; }
    public int? AdministradorId { get; set; }
    public string EstadoAnterior { get; set; } = string.Empty;
    public string EstadoNuevo { get; set; } = string.Empty;
    public string? Mensaje { get; set; }
    public DateTime FechaCambio { get; set; } = DateTime.UtcNow;

    public Denuncia Denuncia { get; set; } = null!;
    public Administrador? Administrador { get; set; }
}

