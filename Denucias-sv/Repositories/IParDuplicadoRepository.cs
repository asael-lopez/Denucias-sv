using SistemasDenuncias.Models;

namespace SistemasDenuncias.Repositories;

public interface IParDuplicadoRepository
{
    Task<ParDuplicado?> ObtenerPorIdAsync(int id);
    Task<ParDuplicado?> ObtenerPorDenunciasAsync(int denunciaAId, int denunciaBId);
    IQueryable<ParDuplicado> Consultar();
    Task AgregarAsync(ParDuplicado par);
    Task GuardarAsync();
}
