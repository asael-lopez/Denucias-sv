using Microsoft.AspNetCore.Identity;

namespace SistemasDenuncias.Models;

public class ApplicationUser : IdentityUser<int>
{
    public string Dui { get; set; } = string.Empty;
    public string NombreCompleto { get; set; } = string.Empty;
    public string? Categoria { get; set; }
    public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
    public bool Activo { get; set; } = true;
}
