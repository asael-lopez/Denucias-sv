using System.ComponentModel.DataAnnotations;

namespace SistemasDenuncias.ViewModels.Api;

public class SolicitarTokenRequest
{
    [Required, RegularExpression("^(ciudadano|administrador)$")]
    public string TipoCuenta { get; set; } = string.Empty;

    [Required, RegularExpression("^\\d{8}-\\d$")]
    public string Dui { get; set; } = string.Empty;

    [Required, StringLength(72, MinimumLength = 12)]
    public string Password { get; set; } = string.Empty;
}

public class TokenResponse
{
    public string AccessToken { get; init; } = string.Empty;
    public string TokenType { get; init; } = "Bearer";
    public DateTime ExpiresAt { get; init; }
}
