using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Repositories;

public class DenunciaRepository : IDenunciaRepository
{
    private readonly ApplicationDbContext _db;

    public DenunciaRepository(ApplicationDbContext db) => _db = db;

    public Task<Denuncia?> ObtenerPorIdAsync(int id) =>
        Consultar().FirstOrDefaultAsync(x => x.Id == id);

    public Task<Denuncia?> ObtenerPorTicketAsync(string ticket) =>
        Consultar().FirstOrDefaultAsync(x => x.Ticket == ticket);

    public Task<bool> ExisteTicketAsync(string ticket) =>
        _db.Denuncias.AnyAsync(x => x.Ticket == ticket);

    public async Task AgregarAsync(Denuncia denuncia)
    {
        _db.Denuncias.Add(denuncia);
        await _db.SaveChangesAsync();
    }

    public Task GuardarAsync() => _db.SaveChangesAsync();

    public IQueryable<Denuncia> Consultar() =>
        _db.Denuncias
            .Include(x => x.Ciudadano)
            .Include(x => x.CreadaPorAdministrador)
            .Include(x => x.Evidencias)
            .Include(x => x.DenunciaPrincipal)
            .Include(x => x.Historial)
                .ThenInclude(h => h.Administrador);
}
