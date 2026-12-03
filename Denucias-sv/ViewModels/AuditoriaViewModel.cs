using SistemasDenuncias.Models;

namespace SistemasDenuncias.ViewModels;

public class AuditoriaViewModel
{
    public IReadOnlyList<AuditoriaEvento> Eventos { get; set; } = Array.Empty<AuditoriaEvento>();
    public int Pagina { get; set; } = 1;
    public int Tamano { get; set; } = 20;
    public int Total { get; set; }
}
