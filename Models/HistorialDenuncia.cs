namespace SistemasDenuncias.Models;

public class HistorialDenuncia
{
    public int Id { get; set; }
    public int DenunciaId { get; set; }
    public int? EstadoId { get; set; }
    public int? PrioridadId { get; set; }
    public int? DepartamentoId { get; set; }
    public int? CiudadanoId { get; set; }
    public int? AdministradorId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Detalle { get; set; } = string.Empty;
    public string ActorNombre { get; set; } = string.Empty;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;

    public Denuncia? Denuncia { get; set; }
    public Estado? Estado { get; set; }
    public Prioridad? Prioridad { get; set; }
    public Departamento? Departamento { get; set; }
    public Ciudadano? Ciudadano { get; set; }
    public Administrador? Administrador { get; set; }
}
