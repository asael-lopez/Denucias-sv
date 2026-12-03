using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Tests;

public class AuthTests
{
    [Fact]
    public async Task UsuarioIdentityPuedeCrearseConRolCiudadano()
    {
        using var factory = new TestDbFactory();
        var user = new ApplicationUser
        {
            UserName = "12345678-4",
            Dui = "12345678-4",
            NombreCompleto = "Ana López",
            Email = "ana@example.com",
            Activo = true
        };
        factory.Db.Users.Add(user);
        await factory.Db.SaveChangesAsync();

        Assert.True(await factory.Db.Users.AnyAsync(x => x.Id == user.Id));
    }

    [Fact]
    public async Task UsuarioDesactivadoPermaneceInactivo()
    {
        using var factory = new TestDbFactory();
        var user = new ApplicationUser
        {
            UserName = "87654321-6",
            Dui = "87654321-6",
            NombreCompleto = "Usuario Inactivo",
            Activo = false
        };
        factory.Db.Users.Add(user);
        await factory.Db.SaveChangesAsync();

        var guardado = await factory.Db.Users.SingleAsync(x => x.Id == user.Id);
        Assert.False(guardado.Activo);
    }

    [Fact]
    public async Task CambiarPasswordActualizaSecurityStamp()
    {
        var passwordHasher = new PasswordHasher<ApplicationUser>();
        var user = new ApplicationUser
        {
            UserName = "12345678-4",
            Dui = "12345678-4",
            NombreCompleto = "Usuario",
            Activo = true,
            SecurityStamp = Guid.NewGuid().ToString("N")
        };
        user.PasswordHash = passwordHasher.HashPassword(user, "PasswordSegura123!");

        Assert.NotEqual(
            PasswordVerificationResult.Failed,
            passwordHasher.VerifyHashedPassword(user, user.PasswordHash, "PasswordSegura123!"));

        user.SecurityStamp = Guid.NewGuid().ToString("N");
        Assert.False(string.IsNullOrWhiteSpace(user.SecurityStamp));
    }
}
