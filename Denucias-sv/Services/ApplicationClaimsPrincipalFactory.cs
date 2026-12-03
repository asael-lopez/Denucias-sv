using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Services;

public sealed class ApplicationClaimsPrincipalFactory
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>
{
    private readonly ApplicationDbContext _db;

    public ApplicationClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IOptions<IdentityOptions> options,
        ApplicationDbContext db)
        : base(userManager, roleManager, options)
    {
        _db = db;
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(
        ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        var ciudadano = await _db.Ciudadanos
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Dui == user.Dui);
        if (ciudadano != null)
            identity.AddClaim(new Claim("ciudadano_id", ciudadano.Id.ToString()));

        var administrador = await _db.Administradores
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Dui == user.Dui);
        if (administrador != null)
        {
            identity.AddClaim(new Claim(
                "administrador_id",
                administrador.Id.ToString()));

            if (!string.IsNullOrWhiteSpace(administrador.Categoria))
                identity.AddClaim(new Claim("categoria", administrador.Categoria));
        }

        return identity;
    }
}
