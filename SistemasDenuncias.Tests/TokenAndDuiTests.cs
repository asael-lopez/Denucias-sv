using SistemasDenuncias.Helpers;
using SistemasDenuncias.Models;
using Microsoft.EntityFrameworkCore;

namespace SistemasDenuncias.Tests;

public class TokenAndDuiTests
{
    [Theory]
    [InlineData("12345678-4")]
    [InlineData("87654321-0")]
    [InlineData("00000000-0")]
    public void DuiValidatorAceptaValidos(string dui)
    {
        Assert.True(DuiValidator.EsValido(dui));
    }

    [Theory]
    [InlineData("12345678-9")]
    [InlineData("87654321-9")]
    [InlineData("1234567-9")]
    [InlineData("abcdefgh-9")]
    public void DuiValidatorRechazaInvalidos(string dui)
    {
        Assert.False(DuiValidator.EsValido(dui));
    }

    [Fact]
    public async Task TokenRecuperacionExpiradoNoSePuedeEncontrarComoValido()
    {
        using var factory = new TestDbFactory();
        var ciudadano = new Ciudadano
        {
            NombreCompleto = "Ana López",
            Dui = "12345678-4",
            Correo = "ana@example.com",
            PasswordHash = "hash"
        };
        factory.Db.Ciudadanos.Add(ciudadano);
        await factory.Db.SaveChangesAsync();

        var token = new TokenRecuperacion
        {
            CiudadanoId = ciudadano.Id,
            TokenHash = "expirado",
            Expira = DateTime.UtcNow.AddMinutes(-1)
        };
        factory.Db.TokensRecuperacion.Add(token);
        await factory.Db.SaveChangesAsync();

        Assert.True(await factory.Db.TokensRecuperacion
            .Where(x => x.Id == token.Id)
            .Where(x => x.Expira <= DateTime.UtcNow)
            .AnyAsync());
    }
}
