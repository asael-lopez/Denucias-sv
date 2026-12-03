namespace SistemasDenuncias.Services;

public interface IAuditoriaService
{
    Task RegistrarAsync(
        string accion,
        string entidad,
        string? entidadId,
        int? usuarioId,
        string? rol,
        string ip);
}
