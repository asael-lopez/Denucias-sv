using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Data;
using SistemasDenuncias.Helpers;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;

namespace SistemasDenuncias.Services;

public class AuthService : IAuthService
{
    public const int MinPassword = 12;
    public const int MaxPassword = 72;
    private static readonly string[] PasswordsComunes =
        ["123456789012", "password1234", "contraseña123", "qwertyuiop12"];

    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly RoleManager<ApplicationRole> _roles;
    private readonly ApplicationDbContext _db;
    private readonly ICiudadanoRepository _ciudadanos;
    private readonly IAdministradorRepository _admins;
    private readonly IAuditoriaService _auditoria;

    public AuthService(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        RoleManager<ApplicationRole> roles,
        ApplicationDbContext db,
        ICiudadanoRepository ciudadanos,
        IAdministradorRepository admins,
        IAuditoriaService auditoria)
    {
        _users = users;
        _signIn = signIn;
        _roles = roles;
        _db = db;
        _ciudadanos = ciudadanos;
        _admins = admins;
        _auditoria = auditoria;
    }

    public async Task<ResultadoAuth> RegistrarCiudadanoAsync(
        string nombre, string dui, string correo, string password)
    {
        nombre = (nombre ?? "").Trim();
        dui = (dui ?? "").Trim();
        correo = (correo ?? "").Trim().ToLowerInvariant();

        if (nombre.Length is < 3 or > 120) return new(false, "Escribe tu nombre completo.");
        if (!DuiValidator.EsValido(dui)) return new(false, "El DUI no tiene un dígito verificador válido.");
        if (correo.Length > 254 || await _users.FindByEmailAsync(correo) != null)
            return new(false, "Ya existe una cuenta con ese DUI o correo.");
        if (await _users.FindByNameAsync(dui) != null)
            return new(false, "Ya existe una cuenta con ese DUI o correo.");
        var errorPassword = ValidarPassword(password);
        if (errorPassword != null) return new(false, errorPassword);

        var user = new ApplicationUser
        {
            UserName = dui,
            Dui = dui,
            NombreCompleto = nombre,
            Email = correo,
            EmailConfirmed = true,
            Activo = true
        };
        await using var tx = await _db.Database.BeginTransactionAsync();
        var result = await _users.CreateAsync(user, password);
        if (!result.Succeeded)
            return new(false, result.Errors.FirstOrDefault()?.Description ?? "No se pudo crear la cuenta.");
        var roleResult = await _users.AddToRoleAsync(user, Roles.Ciudadano);
        if (!roleResult.Succeeded)
            return new(false, "No se pudo asignar el rol de ciudadano.");

        var ciudadanoLegado = await _ciudadanos.ObtenerPorDuiAsync(dui);
        if (ciudadanoLegado == null)
        {
            ciudadanoLegado = new Ciudadano
            {
                NombreCompleto = nombre,
                Dui = dui,
                Correo = correo
            };
            ciudadanoLegado.PasswordHash =
                new Microsoft.AspNetCore.Identity.PasswordHasher<Ciudadano>()
                    .HashPassword(ciudadanoLegado, password);
            await _ciudadanos.AgregarAsync(ciudadanoLegado);
        }
        await tx.CommitAsync();
        return new(true);
    }

    public async Task<ResultadoLoginUnificado> LoginUnificadoAsync(
        string dui, string password, string ip)
    {
        dui = (dui ?? "").Trim();
        var user = await _users.FindByNameAsync(dui);
        if (user == null || !user.Activo)
        {
            await RegistrarResultadoLoginAsync(false, null, ip);
            return new(false, "DUI o contraseña incorrectos.", null, null, null);
        }

        var result = await _signIn.PasswordSignInAsync(
            user, password ?? "", isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            await _auditoria.RegistrarAsync(
                "login_exitoso", "Sesion", user.Id.ToString(), user.Id,
                null, ip);
            var roles = await _users.GetRolesAsync(user);
            if (roles.Contains(Roles.Ciudadano))
                return new(true, null, TipoCuentaLogin.Ciudadano, null, null, user);
            return new(true, null, TipoCuentaLogin.Administrador, null, null, user);
        }

        await RegistrarResultadoLoginAsync(false, user.Id, ip);
        var error = result.IsLockedOut
            ? "Demasiados intentos fallidos. Intenta de nuevo en 15 minutos."
            : "DUI o contraseña incorrectos.";
        return new(false, error, null, null, null);
    }

    public async Task<ResultadoAuth> CrearAdministradorAreaAsync(
        string nombre, string dui, string password, string categoria)
    {
        nombre = (nombre ?? "").Trim();
        dui = (dui ?? "").Trim();
        if (nombre.Length is < 3 or > 120) return new(false, "Escribe el nombre completo.");
        if (!DuiValidator.EsValido(dui)) return new(false, "El DUI no tiene un dígito verificador válido.");
        if (!CategoriasDenuncia.Todas.Contains(categoria)) return new(false, "Selecciona un área válida.");
        var errorPassword = ValidarPassword(password);
        if (errorPassword != null) return new(false, errorPassword);
        if (await _users.FindByNameAsync(dui) != null)
            return new(false, "Ya existe un administrador con ese DUI.");

        var correo = $"{dui.Replace("-", "")}@local.invalid";
        var user = new ApplicationUser
        {
            UserName = dui,
            Dui = dui,
            NombreCompleto = nombre,
            Email = correo,
            EmailConfirmed = true,
            Categoria = categoria,
            Activo = true
        };
        await using var tx = await _db.Database.BeginTransactionAsync();
        var result = await _users.CreateAsync(user, password);
        if (!result.Succeeded)
            return new(false, result.Errors.FirstOrDefault()?.Description ?? "No se pudo crear el administrador.");
        var roleResult = await _users.AddToRoleAsync(user, Roles.AdminArea);
        if (!roleResult.Succeeded)
            return new(false, "No se pudo asignar el rol administrativo.");
        var stampResult = await _users.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
            return new(false, "No se pudo inicializar la sesión del administrador.");

        var administradorLegado = await _admins.ObtenerPorDuiAsync(dui);
        if (administradorLegado == null)
        {
            administradorLegado = new Administrador
            {
                NombreCompleto = nombre,
                Dui = dui,
                Rol = RolAdministrador.Area,
                Categoria = categoria
            };
            administradorLegado.PasswordHash =
                new Microsoft.AspNetCore.Identity.PasswordHasher<Administrador>()
                    .HashPassword(administradorLegado, password);
            await _admins.AgregarAsync(administradorLegado);
        }
        await tx.CommitAsync();
        return new(true);
    }

    public async Task<string?> SolicitarRecuperacionAsync(string correo)
    {
        correo = (correo ?? "").Trim().ToLowerInvariant();
        var user = await _users.FindByEmailAsync(correo);
        if (user == null || !user.Activo) return null;
        var token = await _users.GeneratePasswordResetTokenAsync(user);
        var ciudadano = await _ciudadanos.ObtenerPorCorreoAsync(correo);
        if (ciudadano != null)
        {
            var anteriores = await _db.TokensRecuperacion
                .Where(x => x.CiudadanoId == ciudadano.Id && !x.Usado)
                .ToListAsync();
            foreach (var anterior in anteriores) anterior.Usado = true;
            _db.TokensRecuperacion.Add(new TokenRecuperacion
            {
                CiudadanoId = ciudadano.Id,
                TokenHash = HashToken(token),
                Expira = DateTime.UtcNow.AddMinutes(30)
            });
            await _db.SaveChangesAsync();
        }
        return token;
    }

    public async Task<bool> TokenRecuperacionValidoAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        var hash = HashToken(token);
        var registro = await _db.TokensRecuperacion
            .FirstOrDefaultAsync(x => x.TokenHash == hash && !x.Usado && x.Expira > DateTime.UtcNow);
        if (registro == null) return false;
        var ciudadano = await _ciudadanos.ObtenerPorIdAsync(registro.CiudadanoId);
        if (ciudadano == null) return false;
        var user = await _users.FindByNameAsync(ciudadano.Dui);
        return user != null &&
            await _users.VerifyUserTokenAsync(
                user, "DataProtector",
                "ResetPassword", token);
    }

    public async Task<ResultadoAuth> RestablecerPasswordAsync(string token, string nuevaPassword)
    {
        var errorPassword = ValidarPassword(nuevaPassword);
        if (errorPassword != null) return new(false, errorPassword);
        var registro = await _db.TokensRecuperacion
            .FirstOrDefaultAsync(x =>
                x.TokenHash == HashToken(token) &&
                !x.Usado &&
                x.Expira > DateTime.UtcNow);
        if (registro == null) return new(false, "El enlace no es válido o ya venció.");
        var ciudadano = await _ciudadanos.ObtenerPorIdAsync(registro.CiudadanoId);
        var usuario = ciudadano == null
            ? null
            : await _users.FindByNameAsync(ciudadano.Dui);
        if (usuario == null) return new(false, "El enlace no es válido o ya venció.");
        var result = await _users.ResetPasswordAsync(usuario, token, nuevaPassword);
        if (!result.Succeeded)
            return new(false, "El enlace no es válido o ya venció.");
        registro.Usado = true;
        await _db.SaveChangesAsync();
        await _users.UpdateSecurityStampAsync(usuario);
        return new(true);
    }

    public async Task<ResultadoAuth> ActualizarPerfilAsync(int ciudadanoId, string nombre, string correo)
    {
        nombre = (nombre ?? "").Trim();
        correo = (correo ?? "").Trim().ToLowerInvariant();
        var ciudadano = await _ciudadanos.ObtenerPorIdAsync(ciudadanoId);
        if (ciudadano == null) return new(false, "No se encontró tu cuenta.");
        if (await _ciudadanos.ExisteCorreoAsync(correo, ciudadanoId))
            return new(false, "Ese correo ya está en uso por otra cuenta.");

        var user = await _users.FindByNameAsync(ciudadano.Dui);
        if (user == null) return new(false, "No se encontró tu cuenta.");
        user.NombreCompleto = nombre;
        user.Email = correo;
        user.NormalizedEmail = correo.ToUpperInvariant();
        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded) return new(false, "Ese correo ya está en uso por otra cuenta.");
        ciudadano.NombreCompleto = nombre;
        ciudadano.Correo = correo;
        await _ciudadanos.GuardarAsync();
        return new(true);
    }

    public async Task<ResultadoAuth> CambiarPasswordAsync(int ciudadanoId, string actual, string nueva)
    {
        var errorPassword = ValidarPassword(nueva);
        if (errorPassword != null) return new(false, errorPassword);
        var ciudadano = await _ciudadanos.ObtenerPorIdAsync(ciudadanoId);
        var user = ciudadano == null ? null : await _users.FindByNameAsync(ciudadano.Dui);
        if (user == null) return new(false, "No se encontró tu cuenta.");
        var result = await _users.ChangePasswordAsync(user, actual ?? "", nueva);
        if (!result.Succeeded) return new(false, "La contraseña actual no es correcta.");
        await _users.UpdateSecurityStampAsync(user);
        return new(true);
    }

    public async Task<ResultadoAuth> CambiarPasswordAdministradorAsync(
        int administradorId, string actual, string nueva)
    {
        var errorPassword = ValidarPassword(nueva);
        if (errorPassword != null) return new(false, errorPassword);
        var admin = await _admins.ObtenerPorIdAsync(administradorId);
        var user = admin == null ? null : await _users.FindByNameAsync(admin.Dui);
        if (user == null) return new(false, "No se encontró tu cuenta.");
        var result = await _users.ChangePasswordAsync(user, actual ?? "", nueva);
        if (!result.Succeeded) return new(false, "La contraseña actual no es correcta.");
        await _users.UpdateSecurityStampAsync(user);
        return new(true);
    }

    public async Task<ResultadoAuth> RestablecerPasswordAdministradorAsync(
        int administradorId, string nueva)
    {
        var errorPassword = ValidarPassword(nueva);
        if (errorPassword != null) return new(false, errorPassword);
        var admin = await _admins.ObtenerPorIdAsync(administradorId);
        var user = admin == null ? null : await _users.FindByNameAsync(admin.Dui);
        if (user == null) return new(false, "No se encontró el administrador de área.");
        var token = await _users.GeneratePasswordResetTokenAsync(user);
        var result = await _users.ResetPasswordAsync(user, token, nueva);
        if (!result.Succeeded) return new(false, "No se pudo restablecer la contraseña.");
        await _users.UpdateSecurityStampAsync(user);
        return new(true);
    }

    private static string? ValidarPassword(string? password)
    {
        if (string.IsNullOrEmpty(password) ||
            password.Length < MinPassword ||
            password.Length > MaxPassword)
            return $"La contraseña debe tener entre {MinPassword} y {MaxPassword} caracteres.";
        if (PasswordsComunes.Contains(password.ToLowerInvariant()))
            return "La contraseña es demasiado común.";
        return null;
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private async Task RegistrarResultadoLoginAsync(bool exitoso, int? userId, string ip)
    {
        await _auditoria.RegistrarAsync(
            exitoso ? "login_exitoso" : "login_fallido",
            "Sesion",
            userId?.ToString(),
            userId,
            null,
            ip);
    }
}
