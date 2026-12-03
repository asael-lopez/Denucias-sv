using SistemasDenuncias.Models;

namespace SistemasDenuncias.Services;

public interface ICookieSignInService
{
    Task FirmarCiudadanoAsync(HttpContext httpContext, Ciudadano ciudadano);
    Task FirmarAdministradorAsync(HttpContext httpContext, Administrador administrador);
}
