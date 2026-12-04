using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.Claims;
using System.Text;
using SistemasDenuncias.Controllers;
using SistemasDenuncias.Helpers;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;
using SistemasDenuncias.Services;
using SistemasDenuncias.ViewModels;

namespace SistemasDenuncias.Tests;

public sealed class NoopEmailSender : IEmailSender
{
    public Task EnviarAsync(string destino, string asunto, string cuerpo) =>
        Task.CompletedTask;
}

public class DenunciaTests
{
    [Fact]
    public async Task AdminAreaSoloVeSuCategoria()
    {
        using var factory = new TestDbFactory();
        var service = CrearService(factory);

        var ciudadano = new Ciudadano
        {
            NombreCompleto = "Ciudadano Uno",
            Dui = "12345678-4",
            Correo = "uno@example.com",
            PasswordHash = new PasswordHasher<Ciudadano>().HashPassword(new Ciudadano(), "PasswordSegura123!")
        };
        factory.Db.Ciudadanos.Add(ciudadano);
        await factory.Db.SaveChangesAsync();
        var bacheo = await service.CrearCiudadanoAsync(ciudadano.Id, new CrearDenunciaViewModel
        {
            Categoria = "Bacheo",
            Descripcion = "Bache grande",
            Direccion = "Calle Central",
            Latitud = 13.7m,
            Longitud = -89.1m
        }, null);
        await service.CrearCiudadanoAsync(ciudadano.Id, new CrearDenunciaViewModel
        {
            Categoria = "Desechos sólidos",
            Descripcion = "Desechos acumulados",
            Direccion = "Colonia Norte"
        }, null);

        var visible = await service.ObtenerPorIdAsync(
            bacheo!.Id, null, 99, false, "Bacheo");
        var ajena = await service.ObtenerPorIdAsync(
            (await factory.Db.Denuncias.SingleAsync(x => x.Categoria == "Desechos sólidos")).Id,
            null, 99, false, "Bacheo");

        Assert.NotNull(visible);
        Assert.Null(ajena);
    }

    [Fact]
    public async Task CiudadanoSoloVeSusDenuncias()
    {
        using var factory = new TestDbFactory();
        var service = CrearService(factory);
        factory.Db.Ciudadanos.AddRange(
            new Ciudadano
            {
                NombreCompleto = "Ciudadano Uno",
                Dui = "12345678-4",
                Correo = "uno@example.com",
                PasswordHash = "hash"
            },
            new Ciudadano
            {
                NombreCompleto = "Ciudadano Dos",
                Dui = "87654321-1",
                Correo = "dos@example.com",
                PasswordHash = "hash"
            });
        await factory.Db.SaveChangesAsync();
        var ciudadanos = await factory.Db.Ciudadanos.OrderBy(x => x.Id).ToListAsync();

        var propia = await service.CrearCiudadanoAsync(ciudadanos[0].Id, new CrearDenunciaViewModel
        {
            Categoria = "Bacheo",
            Descripcion = "Propia",
            Direccion = "Una dirección"
        }, null);
        var ajena = await service.CrearCiudadanoAsync(ciudadanos[1].Id, new CrearDenunciaViewModel
        {
            Categoria = "Bacheo",
            Descripcion = "Ajena",
            Direccion = "Otra dirección"
        }, null);

        Assert.NotNull(await service.ObtenerPorIdAsync(propia!.Id, ciudadanos[0].Id, null, false, null));
        Assert.Null(await service.ObtenerPorIdAsync(ajena!.Id, ciudadanos[0].Id, null, false, null));
    }

    [Fact]
    public async Task DireccionAutomaticaSeGuardaSeparadaDeLaDireccionManual()
    {
        using var factory = new TestDbFactory();
        var service = CrearService(factory);
        var ciudadano = new Ciudadano
        {
            NombreCompleto = "Ciudadano",
            Dui = "12345678-4",
            Correo = "ciudadano@example.com",
            PasswordHash = "hash"
        };
        factory.Db.Ciudadanos.Add(ciudadano);
        await factory.Db.SaveChangesAsync();

        var denuncia = await service.CrearCiudadanoAsync(ciudadano.Id, new CrearDenunciaViewModel
        {
            Categoria = "Bacheo",
            Descripcion = "Bache en la calle",
            Direccion = "Dirección escrita por el ciudadano",
            DireccionAutomatica = "Calle detectada desde el mapa"
        }, null);

        Assert.NotNull(denuncia);
        Assert.Equal("Dirección escrita por el ciudadano", denuncia.Direccion);
        Assert.Equal("Calle detectada desde el mapa", denuncia.DireccionAutomatica);
    }

    [Fact]
    public async Task CambiarEstadoGuardaHistorial()
    {
        using var factory = new TestDbFactory();
        var service = CrearService(factory);
        var ciudadano = new Ciudadano
        {
            NombreCompleto = "Ciudadano",
            Dui = "12345678-4",
            Correo = "ciudadano@example.com",
            PasswordHash = "hash"
        };
        factory.Db.Ciudadanos.Add(ciudadano);
        await factory.Db.SaveChangesAsync();

        var administrador = new Administrador
        {
            NombreCompleto = "Administrador",
            Dui = "87654321-0",
            Rol = RolAdministrador.General,
            PasswordHash = "hash"
        };
        factory.Db.Administradores.Add(administrador);
        await factory.Db.SaveChangesAsync();

        var denuncia = await service.CrearCiudadanoAsync(ciudadano.Id, new CrearDenunciaViewModel
        {
            Categoria = "Bacheo",
            Descripcion = "Bache",
            Direccion = "Calle Uno"
        }, null);

        var cambiada = await service.CambiarEstadoAsync(
            denuncia!.Id,
            new CambiarEstadoDenunciaViewModel
            {
                Estado = EstadosDenuncia.Finalizado,
                Resultado = "Bache reparado"
            },
            administrador.Id,
            true,
            null);

        Assert.True(cambiada);
        Assert.Contains(
            await factory.Db.HistorialEstados.Where(x => x.DenunciaId == denuncia.Id).ToListAsync(),
            x => x.EstadoNuevo == EstadosDenuncia.Finalizado);
    }

    [Fact]
    public async Task FotoInvalidaNoDejaDenunciaParcial()
    {
        using var factory = new TestDbFactory();
        var service = CrearService(factory);
        var ciudadano = new Ciudadano
        {
            NombreCompleto = "Ciudadano",
            Dui = "12345678-4",
            Correo = "ciudadano@example.com",
            PasswordHash = "hash"
        };
        factory.Db.Ciudadanos.Add(ciudadano);
        await factory.Db.SaveChangesAsync();

        var bytes = Encoding.ASCII.GetBytes("archivo no válido");
        using var stream = new MemoryStream(bytes);
        var foto = new FormFile(stream, 0, bytes.Length, "foto", "evidencia.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };

        await Assert.ThrowsAsync<SistemasDenuncias.Exceptions.ValidationException>(() =>
            service.CrearCiudadanoAsync(ciudadano.Id, new CrearDenunciaViewModel
            {
                Categoria = "Bacheo",
                Descripcion = "Bache en la calle",
                Direccion = "Calle Central"
            }, foto));

        Assert.Empty(await factory.Db.Denuncias.ToListAsync());
        Assert.Empty(await factory.Db.HistorialEstados.ToListAsync());
    }

    [Fact]
    public async Task CiudadanoNoPuedeVerEvidenciaDeOtraDenuncia()
    {
        using var factory = new TestDbFactory();
        var propietario = new Ciudadano
        {
            NombreCompleto = "Ciudadano Propietario",
            Dui = "12345678-4",
            Correo = "propietario@example.com",
            PasswordHash = "hash"
        };
        var otroCiudadano = new Ciudadano
        {
            NombreCompleto = "Otro Ciudadano",
            Dui = "87654321-0",
            Correo = "otro@example.com",
            PasswordHash = "hash"
        };
        factory.Db.Ciudadanos.AddRange(propietario, otroCiudadano);
        await factory.Db.SaveChangesAsync();

        var denuncia = new Denuncia
        {
            CiudadanoId = otroCiudadano.Id,
            Ticket = "SOY-2026-000001",
            Categoria = "Bacheo",
            Descripcion = "Bache",
            Direccion = "Calle Central"
        };
        factory.Db.Denuncias.Add(denuncia);
        await factory.Db.SaveChangesAsync();
        var evidencia = new Evidencia
        {
            DenunciaId = denuncia.Id,
            NombreArchivo = "foto.png",
            RutaArchivo = "/uploads/denuncias/foto.png",
            ContentType = "image/png"
        };
        factory.Db.Evidencias.Add(evidencia);
        await factory.Db.SaveChangesAsync();

        var controller = new EvidenciasController(
            factory.Db,
            new TestWebHostEnvironment(),
            new AllowAuthorizationService())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim("ciudadano_id", propietario.Id.ToString()),
                        new Claim(ClaimTypes.Role, Roles.Ciudadano)
                    ], "test"))
                }
            }
        };

        var resultado = await controller.Ver(evidencia.Id);

        Assert.IsType<NotFoundResult>(resultado);
    }

    [Fact]
    public async Task ResolverDuplicadoActualizaAmbosCiudadanos()
    {
        using var factory = new TestDbFactory();
        var (par, admin) = await CrearParDuplicadoAsync(factory);
        var service = CrearDuplicadoService(factory);

        var resultado = await service.ResolverComoDuplicadoAsync(par.Id, admin.Id);

        Assert.Equal("Resuelto", resultado.Estado);
        Assert.Equal(EstadosDenuncia.Duplicada,
            (await factory.Db.Denuncias.FindAsync(par.DenunciaBId))!.Estado);
        Assert.Equal(2, await factory.Db.Notificaciones.CountAsync());
    }

    [Fact]
    public async Task MantenerSeparadasNotificaAQuienesReportaron()
    {
        using var factory = new TestDbFactory();
        var (par, admin) = await CrearParDuplicadoAsync(factory);
        var service = CrearDuplicadoService(factory);

        var resultado = await service.MantenerSeparadasAsync(par.Id, admin.Id);

        Assert.Equal("Resuelto", resultado.Estado);
        Assert.Equal(EstadosParDuplicado.Separadas,
            (await factory.Db.ParesDuplicados.FindAsync(par.Id))!.Estado);
        Assert.Equal(2, await factory.Db.Notificaciones.CountAsync());
    }

    [Fact]
    public void PdfPreservaTildesYGeneraVariasPaginas()
    {
        var denuncia = new Denuncia
        {
            Ticket = "SOY-2026-000001",
            Categoria = "Luminaria dañada",
            Descripcion = "Descripción de prueba con atención ciudadana.",
            FechaCreacion = DateTime.UtcNow
        };
        for (var i = 0; i < 50; i++)
        {
            denuncia.Historial.Add(new HistorialEstado
            {
                EstadoNuevo = "En proceso",
                Mensaje = "Reparación de iluminación pública, atención y revisión del área.",
                FechaCambio = DateTime.UtcNow.AddMinutes(i)
            });
        }

        var pdf = Encoding.Latin1.GetString(PdfDenuncia.Generar(denuncia));

        Assert.Contains("/Count 3", pdf);
        Assert.Contains("Descripción de prueba", pdf);
        Assert.Contains("atención", pdf);
        Assert.Contains("hora de El Salvador", pdf);
    }

    private static DenunciaService CrearService(TestDbFactory factory) =>
        new(
            new DenunciaRepository(factory.Db),
            factory.Db,
            new TestWebHostEnvironment(),
            new DuplicadoService(
                factory.Db,
                new DenunciaRepository(factory.Db),
                new AuditoriaService(factory.Db),
                new NoopEmailSender(),
                NullLogger<DuplicadoService>.Instance),
            new ConfigurationBuilder().AddInMemoryCollection().Build(),
            NullLogger<DenunciaService>.Instance);

    private static DuplicadoService CrearDuplicadoService(TestDbFactory factory) =>
        new(
            factory.Db,
            new DenunciaRepository(factory.Db),
            new AuditoriaService(factory.Db),
            new NoopEmailSender(),
            NullLogger<DuplicadoService>.Instance);

    private static async Task<(ParDuplicado Pair, Administrador Admin)> CrearParDuplicadoAsync(
        TestDbFactory factory)
    {
        var ciudadanoA = new Ciudadano
        {
            NombreCompleto = "Ciudadano A",
            Dui = "12345678-4",
            Correo = "a@example.com",
            PasswordHash = "hash"
        };
        var ciudadanoB = new Ciudadano
        {
            NombreCompleto = "Ciudadano B",
            Dui = "87654321-0",
            Correo = "b@example.com",
            PasswordHash = "hash"
        };
        var admin = new Administrador
        {
            NombreCompleto = "Administrador",
            Dui = "11111111-6",
            Rol = RolAdministrador.General,
            PasswordHash = "hash"
        };
        factory.Db.Ciudadanos.AddRange(ciudadanoA, ciudadanoB);
        factory.Db.Administradores.Add(admin);
        await factory.Db.SaveChangesAsync();

        var denunciaA = new Denuncia
        {
            CiudadanoId = ciudadanoA.Id,
            Ticket = "SOY-2026-000001",
            Categoria = "Bacheo",
            Descripcion = "Bache en la calle",
            Direccion = "Calle Central"
        };
        var denunciaB = new Denuncia
        {
            CiudadanoId = ciudadanoB.Id,
            Ticket = "SOY-2026-000002",
            Categoria = "Bacheo",
            Descripcion = "Otro bache en la calle",
            Direccion = "Calle Central"
        };
        factory.Db.Denuncias.AddRange(denunciaA, denunciaB);
        await factory.Db.SaveChangesAsync();
        var par = new ParDuplicado
        {
            DenunciaAId = denunciaA.Id,
            DenunciaBId = denunciaB.Id,
            Puntaje = 90,
            DistanciaMetros = 20,
            Estado = EstadosParDuplicado.Pendiente,
            FechaDeteccion = DateTime.UtcNow,
            Origen = OrigenParDuplicado.Automatico
        };
        factory.Db.ParesDuplicados.Add(par);
        await factory.Db.SaveChangesAsync();
        return (par, admin);
    }
}

internal sealed class AllowAuthorizationService : IAuthorizationService
{
    public Task<AuthorizationResult> AuthorizeAsync(
        ClaimsPrincipal user,
        object? resource,
        IEnumerable<IAuthorizationRequirement> requirements) =>
        Task.FromResult(AuthorizationResult.Success());

    public Task<AuthorizationResult> AuthorizeAsync(
        ClaimsPrincipal user,
        object? resource,
        string policyName) =>
        Task.FromResult(AuthorizationResult.Success());
}
