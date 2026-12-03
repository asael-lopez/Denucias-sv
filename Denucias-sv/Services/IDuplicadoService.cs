using SistemasDenuncias.Models;

namespace SistemasDenuncias.Services;

public record ResultadoDuplicado(string Estado, ParDuplicado? Par = null);

public interface IDuplicadoService
{
    Task DetectarAsync(int denunciaId);
    Task<ResultadoDuplicado> EnviarAZonaDuplicadosAsync(int denunciaId, int adminActual);
    Task<ResultadoDuplicado> ResolverComoDuplicadoAsync(int parId, int adminActual);
    Task<ResultadoDuplicado> MantenerSeparadasAsync(int parId, int adminActual);
    Task<IReadOnlyList<ParDuplicado>> ListarPendientesAsync(bool esGeneral, string? categoriaArea, int pagina = 1, int tamano = 20);
    Task<ParDuplicado?> ObtenerParAutorizadoAsync(int parId, bool esGeneral, string? categoriaArea);
    Task<int> ContarPendientesAsync(bool esGeneral, string? categoriaArea);
}
