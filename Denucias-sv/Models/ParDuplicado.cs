namespace SistemasDenuncias.Models;

public class ParDuplicado
{
    public int Id { get; set; }
    public int DenunciaAId { get; set; }
    public int DenunciaBId { get; set; }
    public int Puntaje { get; set; }
    public double DistanciaMetros { get; set; }
    public string Estado { get; set; } = EstadosParDuplicado.Pendiente;
    public int? ResueltoPorAdminId { get; set; }
    public DateTime FechaDeteccion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaResolucion { get; set; }
    public string Origen { get; set; } = OrigenParDuplicado.Automatico;

    public Denuncia DenunciaA { get; set; } = null!;
    public Denuncia DenunciaB { get; set; } = null!;
    public Administrador? ResueltoPorAdministrador { get; set; }
}

public static class EstadosParDuplicado
{
    public const string Pendiente = "Pendiente";
    public const string Duplicado = "Duplicado";
    public const string Separadas = "Separadas";
}

public static class OrigenParDuplicado
{
    public const string Automatico = "Automatico";
    public const string Manual = "Manual";
}
