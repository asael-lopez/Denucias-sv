using SistemasDenuncias.Models;

namespace SistemasDenuncias.Services;

public interface IJwtTokenService
{
    (string Token, DateTime Expira) CrearToken(ApplicationUser usuario, IEnumerable<string> roles);
}
