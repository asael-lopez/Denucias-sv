using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;
using SistemasDenuncias.Services;
using SistemasDenuncias.ViewModels.Api;
using Xunit;

namespace SistemasDenuncias.Tests;

public class DenunciaServiceTests
{
    [Fact]
    public async Task CrearAsync_RechazaCoordenadasIncompletas()
    {
        await using var db = CreateContext();
        var service = new DenunciaService(db, NullLogger<DenunciaService>.Instance);

        var result = await service.CrearAsync(
            new CrearDenunciaRequest
            {
                CategoriaId = 1,
                Descripcion = "Descripción suficientemente detallada.",
                Direccion = "Calle de prueba 123",
                Latitud = 13.7m
            },
            ciudadanoId: null,
            administradorId: 1,
            actorNombre: "Prueba",
            categoriaAdmin: null,
            CancellationToken.None);

        Assert.Equal(StatusCodes.Status422UnprocessableEntity, result.StatusCode);
        Assert.Empty(await db.Denuncias.ToListAsync());
    }

    [Fact]
    public async Task CrearAsync_CiudadanoNoPuedeAsignarPrioridad()
    {
        await using var db = CreateContext();
        var service = new DenunciaService(db, NullLogger<DenunciaService>.Instance);

        var result = await service.CrearAsync(
            new CrearDenunciaRequest
            {
                CategoriaId = 1,
                PrioridadId = 1,
                Descripcion = "Descripción suficientemente detallada.",
                Direccion = "Calle de prueba 123"
            },
            ciudadanoId: 7,
            administradorId: null,
            actorNombre: "Ciudadano",
            categoriaAdmin: null,
            CancellationToken.None);

        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        Assert.Empty(await db.Denuncias.ToListAsync());
    }

    [Fact]
    public async Task CrearYActualizarAsync_PersistenEstadoResultadoEHistorial()
    {
        await using var db = CreateContext();
        await SeedCatalogosAsync(db);
        var service = new DenunciaService(db, NullLogger<DenunciaService>.Instance);

        var created = await CrearDenunciaDePruebaAsync(service);

        Assert.True(created.Exito);
        Assert.NotNull(created.Denuncia);

        var updated = await service.ActualizarAsync(
            created.Denuncia!.Id,
            new ActualizarDenunciaRequest
            {
                EstadoId = 2,
                PrioridadId = 2,
                Resultado = "El bache fue reparado."
            },
            administradorId: 1,
            actorNombre: "Administración",
            categoriaAdmin: null,
            CancellationToken.None);

        Assert.True(updated.Exito);
        Assert.Equal("Finalizado", updated.Denuncia!.Estado!.Nombre);
        Assert.Equal("Urgente", updated.Denuncia.Prioridad!.Nombre);
        Assert.Equal("El bache fue reparado.", updated.Denuncia.Resultado);
        Assert.Contains(updated.Denuncia.Historial, item => item.Tipo == "estado");
        Assert.Contains(updated.Denuncia.Historial, item => item.Tipo == "resultado");
    }

    [Fact]
    public async Task ActualizarAsync_NoPermiteFinalizarSinResultado()
    {
        await using var db = CreateContext();
        await SeedCatalogosAsync(db);
        var service = new DenunciaService(db, NullLogger<DenunciaService>.Instance);
        var created = await CrearDenunciaDePruebaAsync(service);

        var result = await service.ActualizarAsync(
            created.Denuncia!.Id,
            new ActualizarDenunciaRequest { EstadoId = 2, PrioridadId = 1 },
            administradorId: 1,
            actorNombre: "Administración",
            categoriaAdmin: null,
            CancellationToken.None);

        Assert.Equal(StatusCodes.Status422UnprocessableEntity, result.StatusCode);
        Assert.Equal("Recibido", (await service.ObtenerAsync(created.Denuncia.Id, CancellationToken.None))!.Estado!.Nombre);
    }

    [Fact]
    public async Task EliminarAsync_ConservaDenunciaYAgregaEventoDeAuditoria()
    {
        await using var db = CreateContext();
        await SeedCatalogosAsync(db);
        var service = new DenunciaService(db, NullLogger<DenunciaService>.Instance);
        var created = await CrearDenunciaDePruebaAsync(service);
        var id = created.Denuncia!.Id;

        var result = await service.EliminarAsync(id, 1, "Administración", CancellationToken.None);

        Assert.Equal(StatusCodes.Status204NoContent, result.StatusCode);
        Assert.Null(await service.ObtenerAsync(id, CancellationToken.None));
        Assert.True((await db.Denuncias.FindAsync(id))!.Eliminada);
        Assert.Contains(await db.HistorialDenuncias.ToListAsync(), item => item.Tipo == "eliminacion");
    }

    [Fact]
    public async Task MarcarDuplicadaAsync_RechazaAutorreferencia()
    {
        await using var db = CreateContext();
        var service = new DenunciaService(db, NullLogger<DenunciaService>.Instance);

        var result = await service.MarcarDuplicadaAsync(5, 5, 1, CancellationToken.None);

        Assert.Equal(StatusCodes.Status422UnprocessableEntity, result.StatusCode);
        Assert.Empty(await db.DenunciasDuplicadas.ToListAsync());
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task SeedCatalogosAsync(ApplicationDbContext db)
    {
        db.Categorias.Add(new Categoria { Id = 1, Nombre = "Bacheo" });
        db.Estados.AddRange(
            new Estado { Id = 1, Nombre = "Recibido", Orden = 1 },
            new Estado { Id = 2, Nombre = "Finalizado", Orden = 2, EsFinal = true });
        db.Prioridades.AddRange(
            new Prioridad { Id = 1, Nombre = "Común", Nivel = 1 },
            new Prioridad { Id = 2, Nombre = "Urgente", Nivel = 2 });
        await db.SaveChangesAsync();
    }

    private static Task<ResultadoDenuncia> CrearDenunciaDePruebaAsync(DenunciaService service) =>
        service.CrearAsync(
            new CrearDenunciaRequest
            {
                CategoriaId = 1,
                Descripcion = "Descripción suficientemente detallada.",
                Direccion = "Calle de prueba 123"
            },
            ciudadanoId: null,
            administradorId: 1,
            actorNombre: "Administración",
            categoriaAdmin: null,
            CancellationToken.None);
}
