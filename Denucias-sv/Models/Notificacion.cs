namespace SistemasDenuncias.Models;

public class Notificacion
{
    public int Id { get; set; }
    public int CiudadanoId { get; set; }
    public int? DenunciaId { get; set; }
    public string Tipo { get; set; } = TiposNotificacion.EstadoCambiado;
    public string Titulo { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public bool Leida { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;

    public Ciudadano Ciudadano { get; set; } = null!;
    public Denuncia? Denuncia { get; set; }
}

public static class TiposNotificacion
{
    public const string Negada = "Negada";
    public const string Duplicada = "Duplicada";
    public const string EstadoCambiado = "EstadoCambiado";
}
