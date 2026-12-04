using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SistemasDenuncias.Services;

public sealed class SwaggerAuthorizeOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var method = context.MethodInfo;
        var controller = method.DeclaringType;
        if (controller?.IsDefined(typeof(ApiControllerAttribute), inherit: true) != true) return;
        if (method.IsDefined(typeof(AllowAnonymousAttribute), inherit: true)
            || controller.IsDefined(typeof(AllowAnonymousAttribute), inherit: true)) return;

        var authorizeAttributes = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .Concat(method.GetCustomAttributes<AuthorizeAttribute>(inherit: true))
            .ToArray();
        if (authorizeAttributes.Any(attribute =>
                attribute.AuthenticationSchemes?.Contains("Cookies", StringComparison.Ordinal) == true))
            return;
        var controllerHasAuthorization = authorizeAttributes.Length > 0;
        var actionHasAuthorization = method.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any();
        if (!controllerHasAuthorization && !actionHasAuthorization) return;

        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            }] = Array.Empty<string>()
        });
    }
}
