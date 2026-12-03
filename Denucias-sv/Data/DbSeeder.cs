using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Helpers;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;
using SistemasDenuncias.Services;

namespace SistemasDenuncias.Data;

/// <summary>
/// Crea el administrador general inicial. La contraseña NO está en el código:
/// se lee de la configuración (SeedAdminGeneral:Password), idealmente desde user-secrets.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        try
        {
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var admins = scope.ServiceProvider.GetRequiredService<IAdministradorRepository>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Administrador>>();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var dui = config["SeedAdminGeneral:Dui"];
            if (!string.IsNullOrWhiteSpace(dui) &&
                await db.Ciudadanos.AnyAsync(x => x.Dui == dui))
            {
                throw new InvalidOperationException(
                    "SeedAdminGeneral:Dui ya pertenece a una cuenta ciudadana.");
            }
            var administradorSemilla = string.IsNullOrWhiteSpace(dui)
                ? null
                : await admins.ObtenerPorDuiAsync(dui);
            if (administradorSemilla == null)
            {
                if (!string.IsNullOrWhiteSpace(dui) &&
                    await db.Users.AnyAsync(x => x.Dui == dui))
                {
                    throw new InvalidOperationException(
                        "SeedAdminGeneral:Dui ya pertenece a una cuenta Identity sin administrador legado.");
                }

                var nombre = config["SeedAdminGeneral:NombreCompleto"] ?? "Administrador General";
                var password = config["SeedAdminGeneral:Password"];

                if (!DuiValidator.EsValido(dui))
                {
                    logger.LogWarning(
                        "No se creó el administrador general: el DUI semilla {Dui} no es válido.",
                        dui);
                }
                else if (!string.IsNullOrWhiteSpace(password))
                {
                    var admin = new Administrador
                    {
                        NombreCompleto = nombre,
                        Dui = dui!,
                        Rol = RolAdministrador.General,
                        Categoria = null
                    };
                    admin.PasswordHash = hasher.HashPassword(admin, password);
                    await admins.AgregarAsync(admin);
                    logger.LogInformation("Administrador general creado (DUI {Dui}).", dui);
                }
                else
                {
                    logger.LogWarning(
                        "No se creó el administrador general: falta SeedAdminGeneral:Password.");
                }
            }
            else if (administradorSemilla.Rol != RolAdministrador.General)
            {
                throw new InvalidOperationException(
                    "SeedAdminGeneral:Dui ya pertenece a un administrador de área.");
            }

            var env = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
            await SeedEjemploDuplicadosAsync(scope.ServiceProvider, env, logger);
            await MigrarUsuariosIdentityAsync(scope.ServiceProvider);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo ejecutar el seeder.");
            throw;
        }
    }

    private static async Task MigrarUsuariosIdentityAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();

        foreach (var nombreRol in new[] { Roles.Ciudadano, Roles.AdminGeneral, Roles.AdminArea })
        {
            if (!await roleManager.RoleExistsAsync(nombreRol))
            {
                var rol = new ApplicationRole { Name = nombreRol, NormalizedName = nombreRol.ToUpperInvariant() };
                ExigirIdentitySuccess(
                    await roleManager.CreateAsync(rol),
                    $"No se pudo crear el rol {nombreRol}.");
            }
        }

        foreach (var ciudadano in await db.Ciudadanos.AsNoTracking().ToListAsync())
        {
            var user = await userManager.FindByNameAsync(ciudadano.Dui);
            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = ciudadano.Dui,
                    NormalizedUserName = ciudadano.Dui,
                    Dui = ciudadano.Dui,
                    NombreCompleto = ciudadano.NombreCompleto,
                    Email = ciudadano.Correo,
                    NormalizedEmail = ciudadano.Correo.ToUpperInvariant(),
                    EmailConfirmed = true,
                    Activo = true,
                    FechaRegistro = ciudadano.FechaCreacion,
                    PasswordHash = ciudadano.PasswordHash
                };
                ExigirIdentitySuccess(
                    await userManager.CreateAsync(user),
                    $"No se pudo importar el ciudadano con DUI {ciudadano.Dui} a Identity.");
            }
            if (!await userManager.IsInRoleAsync(user, Roles.Ciudadano))
                ExigirIdentitySuccess(
                    await userManager.AddToRoleAsync(user, Roles.Ciudadano),
                    $"No se pudo asignar el rol de ciudadano a {ciudadano.Dui}.");
        }

        foreach (var admin in await db.Administradores.AsNoTracking().ToListAsync())
        {
            var user = await userManager.FindByNameAsync(admin.Dui);
            if (user == null)
            {
                var correo = $"{admin.Dui.Replace("-", "")}@local.invalid";
                user = new ApplicationUser
                {
                    UserName = admin.Dui,
                    NormalizedUserName = admin.Dui,
                    Dui = admin.Dui,
                    NombreCompleto = admin.NombreCompleto,
                    Categoria = admin.Categoria,
                    Email = correo,
                    NormalizedEmail = correo.ToUpperInvariant(),
                    EmailConfirmed = true,
                    Activo = true,
                    FechaRegistro = admin.FechaCreacion,
                    PasswordHash = admin.PasswordHash
                };
                ExigirIdentitySuccess(
                    await userManager.CreateAsync(user),
                    $"No se pudo importar el administrador con DUI {admin.Dui} a Identity.");
            }
            var rol = admin.Rol == RolAdministrador.General
                ? Roles.AdminGeneral
                : Roles.AdminArea;
            if (!await userManager.IsInRoleAsync(user, rol))
                ExigirIdentitySuccess(
                    await userManager.AddToRoleAsync(user, rol),
                    $"No se pudo asignar el rol administrativo a {admin.Dui}.");
        }
    }

    private static void ExigirIdentitySuccess(IdentityResult resultado, string mensaje)
    {
        if (!resultado.Succeeded)
            throw new InvalidOperationException(
                $"{mensaje} {string.Join("; ", resultado.Errors.Select(x => x.Description))}");
    }

    public static async Task SeedEjemploDuplicadosAsync(
        IServiceProvider services,
        IWebHostEnvironment environment,
        ILogger logger)
    {
        if (!environment.IsDevelopment()) return;

        var db = services.GetRequiredService<ApplicationDbContext>();
        var ciudadanos = services.GetRequiredService<ICiudadanoRepository>();
        var duplicados = services.GetRequiredService<IDuplicadoService>();
        var config = services.GetRequiredService<IConfiguration>();
        var hasher = services.GetRequiredService<IPasswordHasher<Ciudadano>>();
        var password = config["SeedDemo:Password"];

        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "No se creó la demostración de duplicados: falta SeedDemo:Password.");
            return;
        }

        var ciudadana1 = await ciudadanos.ObtenerPorCorreoAsync("demostracion118@example.test");
        if (ciudadana1 == null)
        {
            ciudadana1 = new Ciudadano
            {
                NombreCompleto = "Ciudadana Demostración 118",
                Dui = "12345678-4",
                Correo = "demostracion118@example.test"
            };
            if (!DuiValidator.EsValido(ciudadana1.Dui))
                throw new InvalidOperationException("El DUI de demostración 118 no es válido.");
            ciudadana1.PasswordHash = hasher.HashPassword(ciudadana1, password);
            await ciudadanos.AgregarAsync(ciudadana1);
        }

        var ciudadana2 = await ciudadanos.ObtenerPorCorreoAsync("demostracion123@example.test");
        if (ciudadana2 == null)
        {
            ciudadana2 = new Ciudadano
            {
                NombreCompleto = "Ciudadana Demostración 123",
                Dui = "87654321-0",
                Correo = "demostracion123@example.test"
            };
            if (!DuiValidator.EsValido(ciudadana2.Dui))
                throw new InvalidOperationException("El DUI de demostración 123 no es válido.");
            ciudadana2.PasswordHash = hasher.HashPassword(ciudadana2, password);
            await ciudadanos.AgregarAsync(ciudadana2);
        }

        var hoyLocal = DateTime.UtcNow.EnHoraElSalvador();
        var ayerLocal = hoyLocal.AddDays(-1);
        var ayer418 = new DateTime(
            ayerLocal.Year, ayerLocal.Month, ayerLocal.Day, 16, 18, 0,
            DateTimeKind.Unspecified);
        var hoy1042 = new DateTime(
            hoyLocal.Year, hoyLocal.Month, hoyLocal.Day, 10, 42, 0,
            DateTimeKind.Unspecified);

        var denuncia118 = await db.Denuncias.FirstOrDefaultAsync(x => x.Ticket == "SOY-2026-000118");
        if (denuncia118 == null)
        {
            denuncia118 = new Denuncia
            {
                CiudadanoId = ciudadana1.Id,
                Ticket = "SOY-2026-000118",
                Categoria = "Bacheo",
                Descripcion = "Hundimiento de pavimento cerca del pasaje 4.",
                Direccion = "Calle La Campana, pasaje 4",
                Latitud = 13.7107m,
                Longitud = -89.1400m,
                CoordenadaAproximada = false,
                Estado = EstadosDenuncia.Recibido,
                Prioridad = PrioridadesDenuncia.Urgente,
                FechaCreacion = ConvertirALocalUtc(ayer418)
            };
            db.Denuncias.Add(denuncia118);
            await db.SaveChangesAsync();
        }

        var denuncia123 = await db.Denuncias.FirstOrDefaultAsync(x => x.Ticket == "SOY-2026-000123");
        if (denuncia123 == null)
        {
            denuncia123 = new Denuncia
            {
                CiudadanoId = ciudadana2.Id,
                Ticket = "SOY-2026-000123",
                Categoria = "Bacheo",
                Descripcion = "Bache grande que dificulta el paso de vehículos.",
                Direccion = "Final Calle La Campana",
                Latitud = 13.7100m,
                Longitud = -89.1400m,
                CoordenadaAproximada = false,
                Estado = EstadosDenuncia.Recibido,
                Prioridad = PrioridadesDenuncia.SuperUrgente,
                FechaCreacion = ConvertirALocalUtc(hoy1042)
            };
            db.Denuncias.Add(denuncia123);
            await db.SaveChangesAsync();
        }

        var webRoot = environment.WebRootPath;
        if (!string.IsNullOrWhiteSpace(webRoot))
        {
            var imagenEjemplo = Directory
                .EnumerateFiles(Path.Combine(webRoot, "img"), "*", SearchOption.AllDirectories)
                .FirstOrDefault(x =>
                    x.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                    x.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                    x.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                    x.EndsWith(".webp", StringComparison.OrdinalIgnoreCase));

            if (imagenEjemplo != null)
            {
                var ruta = "/img/" + Path.GetRelativePath(Path.Combine(webRoot, "img"), imagenEjemplo)
                    .Replace('\\', '/');
                await AgregarEvidenciaSiNoExisteAsync(db, denuncia118.Id, ruta);
                await AgregarEvidenciaSiNoExisteAsync(db, denuncia123.Id, ruta);
            }
        }

        await duplicados.DetectarAsync(denuncia118.Id);
        await duplicados.DetectarAsync(denuncia123.Id);

        var pendiente = await db.ParesDuplicados.AnyAsync(x =>
            x.DenunciaAId == denuncia118.Id &&
            x.DenunciaBId == denuncia123.Id &&
            x.Estado == EstadosParDuplicado.Pendiente);
        logger.LogInformation(
            "Demostración de duplicados preparada: {Resultado}.",
            pendiente ? "par pendiente disponible" : "par no generado");
    }

    private static async Task AgregarEvidenciaSiNoExisteAsync(
        ApplicationDbContext db,
        int denunciaId,
        string ruta)
    {
        if (await db.Evidencias.AnyAsync(x => x.DenunciaId == denunciaId)) return;
        db.Evidencias.Add(new Evidencia
        {
            DenunciaId = denunciaId,
            NombreArchivo = Path.GetFileName(ruta),
            RutaArchivo = ruta,
            ContentType = "image/png",
            Tamano = 0
        });
        await db.SaveChangesAsync();
    }

    private static DateTime ConvertirALocalUtc(DateTime local)
    {
        try
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById("America/El_Salvador");
            return TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zona);
        }
        catch (TimeZoneNotFoundException)
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById("Central America Standard Time");
            return TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zona);
        }
    }
}
