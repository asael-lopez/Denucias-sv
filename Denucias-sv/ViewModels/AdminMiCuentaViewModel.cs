namespace SistemasDenuncias.ViewModels;

public class AdminMiCuentaViewModel
{
    public string NombreCompleto { get; set; } = "";
    public string Dui { get; set; } = "";
    public string? Categoria { get; set; }
    public string? Exito { get; set; }
    public string? Error { get; set; }
}
