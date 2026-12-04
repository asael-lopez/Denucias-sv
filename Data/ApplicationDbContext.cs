using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Ciudadano> Ciudadanos => Set<Ciudadano>();
    public DbSet<Administrador> Administradores => Set<Administrador>();
    public DbSet<TokenRecuperacion> TokensRecuperacion => Set<TokenRecuperacion>();
    public DbSet<IntentoAutenticacion> IntentosAutenticacion => Set<IntentoAutenticacion>();

    // Catálogos (Persona 2)
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Departamento> Departamentos => Set<Departamento>();
    public DbSet<Estado> Estados => Set<Estado>();
    public DbSet<Prioridad> Prioridades => Set<Prioridad>();

    public DbSet<Denuncia> Denuncias => Set<Denuncia>();
    public DbSet<HistorialDenuncia> HistorialDenuncias => Set<HistorialDenuncia>();
    public DbSet<EvidenciaDenuncia> EvidenciasDenuncia => Set<EvidenciaDenuncia>();
    public DbSet<DenunciaDuplicada> DenunciasDuplicadas => Set<DenunciaDuplicada>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
