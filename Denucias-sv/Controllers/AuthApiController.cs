using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;
using SistemasDenuncias.Models;
using SistemasDenuncias.Services;

namespace SistemasDenuncias.Controllers;

[ApiController]
[Route("api/auth")]
[IgnoreAntiforgeryToken] // La API usa JWT Bearer, no cookies ni tokens antiforgery.
public sealed class AuthApiController : ControllerBase
{
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IJwtTokenService _jwt;

    public AuthApiController(
        SignInManager<ApplicationUser> signIn,
        UserManager<ApplicationUser> users,
        IJwtTokenService jwt)
    {
        _signIn = signIn;
        _users = users;
        _jwt = jwt;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("auth-ip")]
    public async Task<ActionResult> Login([FromBody] LoginApiViewModel vm)
    {
        if (!ModelState.IsValid)
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Datos de acceso inválidos",
                detail: "Revisa los campos enviados.");

        var user = await _users.FindByNameAsync(vm.Dui.Trim());
        if (user == null || !user.Activo)
            return Unauthorized(ProblemDetailsGenerico(
                StatusCodes.Status401Unauthorized,
                "DUI o contraseña incorrectos."));

        var result = await _signIn.CheckPasswordSignInAsync(
            user, vm.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
            return StatusCode(StatusCodes.Status429TooManyRequests,
                ProblemDetailsGenerico(
                    StatusCodes.Status429TooManyRequests,
                    "Demasiados intentos fallidos. Intenta nuevamente en 15 minutos."));
        if (!result.Succeeded)
            return Unauthorized(ProblemDetailsGenerico(
                StatusCodes.Status401Unauthorized,
                "DUI o contraseña incorrectos."));

        var roles = await _users.GetRolesAsync(user);
        var generado = _jwt.CrearToken(user, roles);
        return Ok(new
        {
            token = generado.Token,
            expira = generado.Expira,
            rol = roles.FirstOrDefault()
        });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult> Me()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier)
                 ?? User.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub);
        if (!int.TryParse(id, out var userId)) return Unauthorized();

        var user = await _users.FindByIdAsync(userId.ToString());
        if (user == null || !user.Activo) return Unauthorized();
        var roles = await _users.GetRolesAsync(user);
        return Ok(new
        {
            id = user.Id,
            nombre = user.NombreCompleto,
            dui = user.Dui,
            categoria = user.Categoria,
            roles
        });
    }

    private static ProblemDetails ProblemDetailsGenerico(int status, string detail) =>
        new()
        {
            Status = status,
            Title = status switch
            {
                StatusCodes.Status401Unauthorized => "No autorizado",
                StatusCodes.Status429TooManyRequests => "Demasiados intentos",
                _ => "Error"
            },
            Detail = detail
        };
}

public sealed class LoginApiViewModel
{
    [Required(ErrorMessage = "Escribe tu DUI.")]
    [StringLength(10, MinimumLength = 10)]
    public string Dui { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe tu contraseña.")]
    [StringLength(72, MinimumLength = 12)]
    public string Password { get; set; } = string.Empty;
}
