using Microsoft.AspNetCore.Authorization;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Authorization;

public static class Politicas
{
    public const string SoloAdmins = "SoloAdmins";
    public const string SoloAdminGeneral = "SoloAdminGeneral";
    public const string SoloCiudadano = "SoloCiudadano";
    public const string PuedeGestionarCategoria = "PuedeGestionarCategoria";
}

public sealed class GestionCategoriaRequirement : IAuthorizationRequirement
{
}

public sealed record CategoriaResource(string Categoria);

public sealed class GestionCategoriaHandler
    : AuthorizationHandler<GestionCategoriaRequirement, CategoriaResource>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        GestionCategoriaRequirement requirement,
        CategoriaResource resource)
    {
        if (context.User.IsInRole(Roles.AdminGeneral))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        if (context.User.IsInRole(Roles.AdminArea))
        {
            var categoriaArea = context.User.FindFirst("categoria")?.Value;
            if (!string.IsNullOrWhiteSpace(categoriaArea) &&
                string.Equals(categoriaArea, resource.Categoria, StringComparison.OrdinalIgnoreCase))
            {
                context.Succeed(requirement);
            }
        }

        return Task.CompletedTask;
    }
}
