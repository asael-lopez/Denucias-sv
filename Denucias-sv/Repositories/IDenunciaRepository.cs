using SistemasDenuncias.Models;

namespace SistemasDenuncias.Repositories;

public interface IDenunciaRepository
{
    Task<Denuncia?> ObtenerPorIdAsync(int id);
    Task<Denuncia?> ObtenerPorTicketAsync(string ticket);
    Task<bool> ExisteTicketAsync(string ticket);
    Task AgregarAsync(Denuncia denuncia);
    Task GuardarAsync();
    IQueryable<Denuncia> Consultar();
}
