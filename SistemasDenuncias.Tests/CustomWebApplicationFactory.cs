using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;
using SistemasDenuncias.Services;

namespace SistemasDenuncias.Tests;

/// <summary>
/// Fábrica de la aplicación web para las pruebas de integración HTTP.
/// Sustituye SQL Server por una base SQLite en memoria, fija un secreto JWT de
/// pruebas y crea las cuentas semilla (ciudadanos y administradores) reutilizando
/// los servicios reales de la aplicación.
/// </summary>
public sealed class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    // Contraseña única de pruebas (cumple la política: 12-72 caracteres).
    public const string PasswordPrueba = "PasswordSegura123!";

    // DUIs con dígito verificador válido.
    public const string DuiCiudadanoA = "12345678-4";
    public const string DuiCiudadanoB = "87654321-0";
    public const string DuiAdminArea = "00000000-0";
    public const string DuiAdminGeneral = "11111111-6";

    public const string CorreoCiudadanoA = "ana@pruebas.local";
    public const string CorreoCiudadanoB = "beto@pruebas.local";

    // Área asignada al administrador de área.
    public const string CategoriaAdminArea = "Bacheo";

    private const string SecretoPrueba =
        "clave-de-pruebas-integracion-sistemas-denuncias-1234567890";

    private readonly SqliteConnection _connection;

    static CustomWebApplicationFactory()
    {
        // Program.cs valida JwtSettings:SecretKey de forma temprana (al construir el builder),
        // antes de que la fábrica aplique su configuración. Por eso el secreto de pruebas se
        // define como variable de entorno del proceso: WebApplication.CreateBuilder las lee
        // al construirse. El entorno "Testing" también evita migraciones y seed de demostración.
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("JwtSettings__Issuer", "SistemasDenuncias.Pruebas");
        Environment.SetEnvironmentVariable("JwtSettings__Audience", "SistemasDenuncias.Pruebas");
        Environment.SetEnvironmentVariable("JwtSettings__SecretKey", SecretoPrueba);
    }

    public CustomWebApplicationFactory()
    {
        // Una sola conexión abierta por fábrica: la base en memoria vive mientras exista.
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            // Quita el DbContext de SQL Server y lo reemplaza por SQLite en memoria.
            // EF Core 10 registra además IDbContextOptionsConfiguration<TContext>: hay que
            // eliminarlo también, de lo contrario quedarían dos proveedores (SQL Server + SQLite).
            var aQuitar = services
                .Where(d =>
                    d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>) ||
                    d.ServiceType == typeof(DbContextOptions) ||
                    d.ServiceType == typeof(ApplicationDbContext) ||
                    (d.ServiceType.IsGenericType &&
                     d.ServiceType.GetGenericTypeDefinition().Name == "IDbContextOptionsConfiguration`1"))
                .ToList();
            foreach (var descriptor in aQuitar) services.Remove(descriptor);
            services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));

            // Crea el esquema ANTES de que Program.cs ejecute DbSeeder, que consulta las tablas.
            using var proveedor = services.BuildServiceProvider();
            using var scope = proveedor.CreateScope();
            scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>()
                .Database.EnsureCreated();
        });
    }

    /// <summary>Crea los roles y las cuentas semilla de las pruebas. Es idempotente.</summary>
    public async Task SeedAsync()
    {
        using var scope = Services.CreateScope();
        var sp = scope.ServiceProvider;

        // Esquema (idempotente por si el servicio aún no lo había creado).
        await sp.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();

        // Roles de la aplicación.
        var roles = sp.GetRequiredService<RoleManager<ApplicationRole>>();
        foreach (var nombre in new[] { Roles.Ciudadano, Roles.AdminGeneral, Roles.AdminArea })
        {
            if (!await roles.RoleExistsAsync(nombre))
                await roles.CreateAsync(new ApplicationRole { Name = nombre });
        }

        // Ciudadanos y administrador de área: se reutilizan los servicios reales.
        var auth = sp.GetRequiredService<IAuthService>();
        await auth.RegistrarCiudadanoAsync("Ana Ciudadana", DuiCiudadanoA, CorreoCiudadanoA, PasswordPrueba);
        await auth.RegistrarCiudadanoAsync("Beto Ciudadano", DuiCiudadanoB, CorreoCiudadanoB, PasswordPrueba);
        await auth.CrearAdministradorAreaAsync("Área Bacheo", DuiAdminArea, PasswordPrueba, CategoriaAdminArea);

        // Administrador general.
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        if (await userManager.FindByNameAsync(DuiAdminGeneral) == null)
        {
            var admins = sp.GetRequiredService<IAdministradorRepository>();
            var hasher = sp.GetRequiredService<IPasswordHasher<Administrador>>();

            var admin = new Administrador
            {
                NombreCompleto = "Administrador General",
                Dui = DuiAdminGeneral,
                Rol = RolAdministrador.General,
                Categoria = null
            };
            admin.PasswordHash = hasher.HashPassword(admin, PasswordPrueba);
            await admins.AgregarAsync(admin);

            var correo = $"{DuiAdminGeneral.Replace("-", "")}@local.invalid";
            var user = new ApplicationUser
            {
                UserName = DuiAdminGeneral,
                Dui = DuiAdminGeneral,
                NombreCompleto = admin.NombreCompleto,
                Email = correo,
                NormalizedEmail = correo.ToUpperInvariant(),
                EmailConfirmed = true,
                Activo = true
            };
            var creado = await userManager.CreateAsync(user, PasswordPrueba);
            if (!creado.Succeeded)
                throw new InvalidOperationException(
                    "No se pudo crear el administrador general de pruebas: " +
                    string.Join("; ", creado.Errors.Select(e => e.Description)));
            await userManager.AddToRoleAsync(user, Roles.AdminGeneral);
        }
    }

    /// <summary>Genera un JWT real para el DUI indicado, sin pasar por el endpoint de login.</summary>
    public async Task<string> CrearTokenAsync(string dui)
    {
        using var scope = Services.CreateScope();
        var sp = scope.ServiceProvider;
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByNameAsync(dui)
            ?? throw new InvalidOperationException($"No existe el usuario de pruebas {dui}.");
        var roles = await userManager.GetRolesAsync(user);
        return sp.GetRequiredService<IJwtTokenService>().CrearToken(user, roles).Token;
    }

    /// <summary>Crea un cliente HTTP con la cabecera Bearer ya configurada.</summary>
    public async Task<HttpClient> CrearClienteAutenticadoAsync(string dui)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await CrearTokenAsync(dui));
        return client;
    }

    /// <summary>Autentica por el endpoint real de login y devuelve el token JWT.</summary>
    public static async Task<string> IniciarSesionAsync(HttpClient client, string dui, string password)
    {
        var respuesta = await client.PostAsJsonAsync("/api/auth/login", new { dui, password });
        respuesta.EnsureSuccessStatusCode();
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("El login no devolvió token.");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}
