using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Services;

public class CookieSignInService : ICookieSignInService
{
    public async Task FirmarCiudadanoAsync(HttpContext httpContext, Ciudadano ciudadano)
    {
        await FirmarAsync(httpContext,
            ciudadano.Id,
            ciudadano.NombreCompleto,
            ciudadano.Dui,
            Roles.Ciudadano,
            null,
            ciudadano.PasswordVersion);
    }

    public async Task FirmarAdministradorAsync(HttpContext httpContext, Administrador administrador)
    {
        var rol = administrador.Rol == RolAdministrador.General
            ? Roles.AdminGeneral
            : Roles.AdminArea;
        await FirmarAsync(
            httpContext,
            administrador.Id,
            administrador.NombreCompleto,
            administrador.Dui,
            rol,
            administrador.Categoria,
            administrador.PasswordVersion);
    }

    private static async Task FirmarAsync(
        HttpContext httpContext,
        int id,
        string nombre,
        string dui,
        string rol,
        string? categoria,
        int passwordVersion)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, id.ToString()),
            new(ClaimTypes.Name, nombre),
            new("dui", dui),
            new(ClaimTypes.Role, rol),
            new("password_version", passwordVersion.ToString())
        };
        if (!string.IsNullOrEmpty(categoria))
            claims.Add(new Claim("categoria", categoria));

        // La app inicia sesión con SignInManager (esquema Identity.Application),
        // así que el refresco manual de cookie debe usar el mismo esquema.
        var identity = new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme);
        await httpContext.SignInAsync(
            IdentityConstants.ApplicationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });
    }
}
