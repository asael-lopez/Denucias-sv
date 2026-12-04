using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemasDenuncias.Models;
using SistemasDenuncias.Services;
using SistemasDenuncias.ViewModels.Api;

namespace SistemasDenuncias.Controllers;

[ApiController]
[Route("api/auth")]
[IgnoreAntiforgeryToken]
public class ApiAuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IJwtTokenService _tokens;

    public ApiAuthController(IAuthService auth, IJwtTokenService tokens)
    {
        _auth = auth;
        _tokens = tokens;
    }

    [HttpPost("token")]
    [AllowAnonymous]
    [EnableRateLimiting("token")]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> CrearToken(
        [FromBody] SolicitarTokenRequest request)
    {
        if (request.TipoCuenta == "ciudadano")
        {
            var ciudadano = await _auth.LoginCiudadanoAsync(request.Dui, request.Password, IpCliente());
            if (!ciudadano.Exito || ciudadano.Usuario == null)
                return Unauthorized(new ProblemDetails
                {
                    Title = "No fue posible autenticar la cuenta.",
                    Detail = ciudadano.Error ?? "DUI o contraseña incorrectos.",
                    Status = StatusCodes.Status401Unauthorized
                });
            return Ok(CrearToken(ciudadano.Usuario.Id.ToString(), ciudadano.Usuario.NombreCompleto,
                ciudadano.Usuario.Dui, Roles.Ciudadano, null));
        }

        var administrador = await _auth.LoginAdministradorAsync(request.Dui, request.Password, IpCliente());
        if (!administrador.Exito || administrador.Usuario == null)
            return Unauthorized(new ProblemDetails
            {
                Title = "No fue posible autenticar la cuenta.",
                Detail = administrador.Error ?? "DUI o contraseña incorrectos.",
                Status = StatusCodes.Status401Unauthorized
            });

        var usuario = administrador.Usuario;
        var rol = usuario.Rol == RolAdministrador.General
            ? Roles.AdminGeneral
            : Roles.AdminArea;
        return Ok(CrearToken(usuario.Id.ToString(), usuario.NombreCompleto, usuario.Dui, rol, usuario.Categoria));
    }

    [HttpGet("token")]
    [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public ActionResult<TokenResponse> CrearTokenParaSesion()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var nombre = User.FindFirstValue(ClaimTypes.Name);
        var dui = User.FindFirstValue("dui");
        var rol = User.FindFirstValue(ClaimTypes.Role);
        var categoria = User.FindFirstValue("categoria");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(nombre)
            || string.IsNullOrWhiteSpace(dui) || string.IsNullOrWhiteSpace(rol))
            return Unauthorized(new ProblemDetails
            {
                Title = "La sesión no contiene los datos necesarios para emitir un token.",
                Status = StatusCodes.Status401Unauthorized
            });

        return Ok(CrearToken(id, nombre, dui, rol, categoria));
    }

    private TokenResponse CrearToken(string id, string nombre, string dui, string rol, string? categoria)
    {
        var token = _tokens.CrearToken(id, nombre, dui, rol, categoria);
        return new TokenResponse { AccessToken = token.AccessToken, ExpiresAt = token.ExpiresAt };
    }

    private string IpCliente() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
}
