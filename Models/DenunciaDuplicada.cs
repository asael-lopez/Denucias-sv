namespace SistemasDenuncias.Models;

public class DenunciaDuplicada
{
    public int Id { get; set; }
    public int DenunciaOriginalId { get; set; }
    public int DenunciaDuplicadaId { get; set; }
    public int? AdministradorId { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;

    public Denuncia? DenunciaOriginal { get; set; }
    public Denuncia? DenunciaRepetida { get; set; }
    public Administrador? Administrador { get; set; }
}
