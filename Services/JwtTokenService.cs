using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;

namespace SistemasDenuncias.Services;

public sealed record JwtCreado(string AccessToken, DateTime ExpiresAt);

public interface IJwtTokenService
{
    JwtCreado CrearToken(string usuarioId, string nombre, string dui, string rol, string? categoria);
    TokenValidationParameters CrearParametrosValidacion();
    string Emisor { get; }
    string Audiencia { get; }
}

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly SymmetricSecurityKey _key;

    public JwtTokenService(byte[] signingKey, string issuer, string audience, TimeSpan lifetime)
    {
        _key = new SymmetricSecurityKey(signingKey);
        Emisor = issuer;
        Audiencia = audience;
        Lifetime = lifetime;
    }

    public string Emisor { get; }
    public string Audiencia { get; }
    public TimeSpan Lifetime { get; }

    public JwtCreado CrearToken(string usuarioId, string nombre, string dui, string rol, string? categoria)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now.Add(Lifetime);
        var claims = new List<Claim>
        {
            new("sub", usuarioId),
            new("name", nombre),
            new("dui", dui),
            new("role", rol)
        };
        if (!string.IsNullOrWhiteSpace(categoria))
            claims.Add(new Claim("categoria", categoria));

        var credentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(Emisor, Audiencia, claims, now, expiresAt, credentials);
        return new JwtCreado(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    public TokenValidationParameters CrearParametrosValidacion() => new()
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = _key,
        ValidateIssuer = true,
        ValidIssuer = Emisor,
        ValidateAudience = true,
        ValidAudience = Audiencia,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = "name",
        RoleClaimType = "role"
    };
}
