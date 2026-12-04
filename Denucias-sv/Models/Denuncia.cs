namespace SistemasDenuncias.Models;

public class Denuncia
{
    public int Id { get; set; }
    public int? CiudadanoId { get; set; }
    public int? CreadaPorAdministradorId { get; set; }
    public string Ticket { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string? DireccionAutomatica { get; set; }
    public string? Referencia { get; set; }
    public decimal? Latitud { get; set; }
    public decimal? Longitud { get; set; }
    public bool CoordenadaAproximada { get; set; } = true;
    public string Estado { get; set; } = EstadosDenuncia.Recibido;
    public string Prioridad { get; set; } = PrioridadesDenuncia.Comun;
    public string? Departamento { get; set; }
    public string? Resultado { get; set; }
    public bool EsDuplicado { get; set; }
    public int? DenunciaOriginalId { get; set; }
    public int? DenunciaPrincipalId { get; set; }
    public string? MotivoNegacion { get; set; }
    public int? NegadaPorAdminId { get; set; }
    public DateTime? FechaNegacion { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaActualizacion { get; set; }

    public Ciudadano? Ciudadano { get; set; }
    public Administrador? CreadaPorAdministrador { get; set; }
    public Administrador? NegadaPorAdministrador { get; set; }
    public Denuncia? DenunciaOriginal { get; set; }
    public ICollection<Denuncia> Duplicados { get; set; } = new List<Denuncia>();
    public Denuncia? DenunciaPrincipal { get; set; }
    public ICollection<Denuncia> DenunciasPrincipales { get; set; } = new List<Denuncia>();
    public ICollection<HistorialEstado> Historial { get; set; } = new List<HistorialEstado>();
    public ICollection<Evidencia> Evidencias { get; set; } = new List<Evidencia>();
}

