using System.Security.Cryptography;
using System.Text;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Services;

public class AuditoriaService : IAuditoriaService
{
    private readonly ApplicationDbContext _db;

    public AuditoriaService(ApplicationDbContext db) => _db = db;

    public async Task RegistrarAsync(
        string accion,
        string entidad,
        string? entidadId,
        int? usuarioId,
        string? rol,
        string ip)
    {
        _db.AuditoriaEventos.Add(new AuditoriaEvento
        {
            Accion = accion,
            Entidad = entidad,
            EntidadId = entidadId,
            UsuarioId = usuarioId,
            RolUsuario = rol,
            IpHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(ip ?? "desconocida"))).ToLowerInvariant(),
            FechaUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }
}
