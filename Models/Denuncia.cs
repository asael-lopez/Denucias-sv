namespace SistemasDenuncias.Models;

public class Denuncia
{
    public int Id { get; set; }
    public string Ticket { get; set; } = string.Empty;
    public int? CiudadanoId { get; set; }
    public int CategoriaId { get; set; }
    public int EstadoId { get; set; }
    public int PrioridadId { get; set; }
    public int? DepartamentoId { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string? Referencia { get; set; }
    public decimal? Latitud { get; set; }
    public decimal? Longitud { get; set; }
    public string? Resultado { get; set; }
    public bool Eliminada { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaEliminacion { get; set; }

    public Ciudadano? Ciudadano { get; set; }
    public Categoria? Categoria { get; set; }
    public Estado? Estado { get; set; }
    public Prioridad? Prioridad { get; set; }
    public Departamento? Departamento { get; set; }
    public ICollection<HistorialDenuncia> Historial { get; set; } = new List<HistorialDenuncia>();
    public ICollection<EvidenciaDenuncia> Evidencias { get; set; } = new List<EvidenciaDenuncia>();
    public ICollection<DenunciaDuplicada> Duplicadas { get; set; } = new List<DenunciaDuplicada>();
    public ICollection<DenunciaDuplicada> DuplicadaDe { get; set; } = new List<DenunciaDuplicada>();
}
