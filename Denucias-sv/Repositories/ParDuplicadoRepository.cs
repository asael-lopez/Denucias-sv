using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Repositories;

public class ParDuplicadoRepository : IParDuplicadoRepository
{
    private readonly ApplicationDbContext _db;

    public ParDuplicadoRepository(ApplicationDbContext db) => _db = db;

    public Task<ParDuplicado?> ObtenerPorIdAsync(int id) =>
        Consultar().FirstOrDefaultAsync(x => x.Id == id);

    public Task<ParDuplicado?> ObtenerPorDenunciasAsync(int denunciaAId, int denunciaBId) =>
        Consultar().FirstOrDefaultAsync(x =>
            x.DenunciaAId == denunciaAId && x.DenunciaBId == denunciaBId);

    public IQueryable<ParDuplicado> Consultar() =>
        _db.ParesDuplicados
            .Include(x => x.DenunciaA).ThenInclude(x => x.Evidencias)
            .Include(x => x.DenunciaB).ThenInclude(x => x.Evidencias)
            .Include(x => x.ResueltoPorAdministrador);

    public async Task AgregarAsync(ParDuplicado par)
    {
        _db.ParesDuplicados.Add(par);
        await _db.SaveChangesAsync();
    }

    public Task GuardarAsync() => _db.SaveChangesAsync();
}
