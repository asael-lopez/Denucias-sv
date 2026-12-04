using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using SistemasDenuncias.Services;
using Xunit;

namespace SistemasDenuncias.Tests;

public class JwtTokenServiceTests
{
    [Fact]
    public void CrearToken_IncluyeRolYCategoriaConVigenciaConfigurada()
    {
        var service = new JwtTokenService(
            Encoding.UTF8.GetBytes(new string('k', 64)),
            "issuer-test",
            "audience-test",
            TimeSpan.FromMinutes(20));

        var created = service.CrearToken("42", "Admin Área", "12345678-9", "AdminArea", "Bacheo");
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(
            created.AccessToken,
            service.CrearParametrosValidacion(),
            out _);

        Assert.Equal("42", principal.FindFirstValue("sub"));
        Assert.Equal("AdminArea", principal.FindFirstValue("role"));
        Assert.Equal("Bacheo", principal.FindFirstValue("categoria"));
        Assert.InRange(
            (created.ExpiresAt - DateTime.UtcNow).TotalMinutes,
            19,
            20);
    }
}
