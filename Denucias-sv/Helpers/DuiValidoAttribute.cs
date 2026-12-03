using System.ComponentModel.DataAnnotations;

namespace SistemasDenuncias.Helpers;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class DuiValidoAttribute : ValidationAttribute
{
    public DuiValidoAttribute()
    {
        ErrorMessage = "El DUI no tiene un dígito verificador válido.";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var dui = value as string;
        return DuiValidator.EsValido(dui)
            ? ValidationResult.Success
            : new ValidationResult(ErrorMessage);
    }
}
