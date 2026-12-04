namespace SistemasDenuncias.ViewModels.Api;

public class DenunciaResponse
{
    public int Id { get; init; }
    public string Ticket { get; init; } = string.Empty;
    public int CategoriaId { get; init; }
    public string Tipo { get; init; } = string.Empty;
    public int EstadoId { get; init; }
    public string Estado { get; init; } = string.Empty;
    public int PrioridadId { get; init; }
    public string Prioridad { get; init; } = string.Empty;
    public int? DepartamentoId { get; init; }
    public string Departamento { get; init; } = string.Empty;
    public string Descripcion { get; init; } = string.Empty;
    public string Direccion { get; init; } = string.Empty;
    public string? Referencia { get; init; }
    public decimal? Latitud { get; init; }
    public decimal? Longitud { get; init; }
    public string? Resultado { get; init; }
    public DateTime FechaCreacion { get; init; }
    public DateTime FechaActualizacion { get; init; }
    public string? DuiCiudadano { get; init; }
    public string? NombreCiudadano { get; init; }
    public IReadOnlyList<HistorialResponse> Historial { get; init; } = Array.Empty<HistorialResponse>();
    public IReadOnlyList<EvidenciaResponse> Evidencias { get; init; } = Array.Empty<EvidenciaResponse>();
}

public class HistorialResponse
{
    public string Tipo { get; init; } = string.Empty;
    public string? Estado { get; init; }
    public string Detalle { get; init; } = string.Empty;
    public string ActorNombre { get; init; } = string.Empty;
    public DateTime Fecha { get; init; }
}

public class EvidenciaResponse
{
    public int Id { get; init; }
    public string Nombre { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
    public long TamanoBytes { get; init; }
    public string Url { get; init; } = string.Empty;
}
