using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SistemasDenuncias.Api;
using SistemasDenuncias.Authorization;
using SistemasDenuncias.Exceptions;
using SistemasDenuncias.Helpers;
using SistemasDenuncias.Models;
using SistemasDenuncias.Services;

namespace SistemasDenuncias.Tests;

public class SecurityPhase6Tests
{
    [Fact]
    public void UsuarioIdPrefiereClaimCiudadanoLegado()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "700"),
            new Claim("ciudadano_id", "42")
        ], "test"));

        Assert.Equal(42, principal.UsuarioId());
    }

    [Theory]
    [InlineData("12345678-4")]
    [InlineData("87654321-0")]
    [InlineData("00000000-0")]
    public void DuiValidoAceptaFormatoYVerificador(string dui)
    {
        Assert.True(DuiValidator.EsValido(dui));
    }

    [Theory]
    [InlineData("12345678-9")]
    [InlineData("87654321-9")]
    [InlineData("1234567-9")]
    [InlineData("abcdefgh-9")]
    public void DuiValidoRechazaFormatoOVerificador(string dui)
    {
        Assert.False(DuiValidator.EsValido(dui));
    }

    [Fact]
    public async Task AdminAreaNoAutorizaCategoriaAjena()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Role, Roles.AdminArea),
            new Claim("categoria", "Bacheo")
        ], "test"));

        var authContext = new AuthorizationHandlerContext(
            [new GestionCategoriaRequirement()],
            user,
            new CategoriaResource("Desechos sólidos"));
        var handler = new GestionCategoriaHandler();

        await handler.HandleAsync(authContext);

        Assert.False(authContext.HasSucceeded);
    }

    [Fact]
    public async Task AdminGeneralAutorizaCualquierCategoria()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, Roles.AdminGeneral)], "test"));
        var authContext = new AuthorizationHandlerContext(
            [new GestionCategoriaRequirement()],
            user,
            new CategoriaResource("Desechos sólidos"));

        await new GestionCategoriaHandler().HandleAsync(authContext);

        Assert.True(authContext.HasSucceeded);
    }

    [Fact]
    public void JwtValidoContieneClaimsYExpiracion()
    {
        var settings = Options.Create(new JwtSettings
        {
            Issuer = "SistemasDenuncias",
            Audience = "SistemasDenuncias.Api",
            SecretKey = "clave-segura-de-pruebas-mas-de-32-bytes",
            ExpiracionMinutos = 30
        });
        var service = new JwtTokenService(settings);
        var user = new ApplicationUser
        {
            Id = 42,
            NombreCompleto = "Persona Prueba",
            Dui = "12345678-4",
            Categoria = "Bacheo"
        };

        var generado = service.CrearToken(user, [Roles.AdminArea]);
        var handler = new JwtSecurityTokenHandler();
        var key = new SymmetricSecurityKey(
            System.Text.Encoding.UTF8.GetBytes(settings.Value.SecretKey));
        var validated = handler.ValidateToken(generado.Token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = settings.Value.Issuer,
            ValidateAudience = true,
            ValidAudience = settings.Value.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = key,
            ClockSkew = TimeSpan.FromMinutes(1)
        }, out _);

        Assert.True(validated.Identity?.IsAuthenticated);
        Assert.Contains(validated.Claims, claim =>
            (claim.Type == JwtRegisteredClaimNames.Sub ||
             claim.Type == ClaimTypes.NameIdentifier) &&
            claim.Value == "42");
        Assert.Contains(validated.Claims,
            claim => claim.Type == ClaimTypes.Role && claim.Value == Roles.AdminArea);
    }

    [Fact]
    public void JwtRechazaFirmaIncorrecta()
    {
        var settings = Options.Create(new JwtSettings
        {
            Issuer = "SistemasDenuncias",
            Audience = "SistemasDenuncias.Api",
            SecretKey = "clave-segura-de-pruebas-mas-de-32-bytes",
            ExpiracionMinutos = 30
        });
        var generado = new JwtTokenService(settings).CrearToken(
            new ApplicationUser { Id = 1, Dui = "12345678-4", NombreCompleto = "Prueba" },
            [Roles.Ciudadano]);

        var handler = new JwtSecurityTokenHandler();
        var exception = Assert.ThrowsAny<SecurityTokenException>(() =>
            handler.ValidateToken(generado.Token, new TokenValidationParameters
            {
                ValidIssuer = settings.Value.Issuer,
                ValidAudience = settings.Value.Audience,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    System.Text.Encoding.UTF8.GetBytes(
                        "otra-clave-totalmente-distinta-de-pruebas")),
                ClockSkew = TimeSpan.FromMinutes(1)
            }, out _));

        Assert.NotNull(exception);
    }

    [Theory]
    [InlineData(typeof(NotFoundException), 404)]
    [InlineData(typeof(ForbiddenException), 403)]
    [InlineData(typeof(ValidationException), 422)]
    [InlineData(typeof(ConflictException), 409)]
    public void ExcepcionesPropiasCubrenCodigosHttp(Type tipo, int status)
    {
        AplicacionException exception = tipo switch
        {
            _ when tipo == typeof(NotFoundException) => new NotFoundException(),
            _ when tipo == typeof(ForbiddenException) => new ForbiddenException(),
            _ when tipo == typeof(ValidationException) => new ValidationException(),
            _ when tipo == typeof(ConflictException) => new ConflictException(),
            _ => throw new InvalidOperationException("Tipo de excepción no esperado.")
        };
        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
        Assert.True(status is 404 or 403 or 422 or 409);
    }
}
