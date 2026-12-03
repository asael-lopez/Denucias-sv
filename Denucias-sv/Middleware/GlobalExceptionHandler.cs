using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SistemasDenuncias.Exceptions;

namespace SistemasDenuncias.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    private readonly IWebHostEnvironment _environment;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger,
        IWebHostEnvironment environment)
    {
        _logger = logger;
        _environment = environment;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext context,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var status = exception switch
        {
            NotFoundException => StatusCodes.Status404NotFound,
            ForbiddenException => StatusCodes.Status403Forbidden,
            ValidationException => StatusCodes.Status422UnprocessableEntity,
            ConflictException => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError
        };

        var correlationId = context.Items
            .TryGetValue(CorrelationIdMiddleware.HeaderName, out var value)
            ? value?.ToString()
            : context.TraceIdentifier;

        _logger.LogError(
            exception,
            "Error no controlado. CorrelationId={CorrelationId}. " +
            "Mensaje={Message}. StackTrace={StackTrace}. InnerException={InnerException}",
            correlationId,
            exception.Message,
            exception.ToString(),
            exception.InnerException?.ToString() ?? "ninguna");

        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/problem+json";
            var detail = status == StatusCodes.Status500InternalServerError &&
                         !_environment.IsDevelopment()
                ? "Ocurrió un error interno."
                : exception.Message;
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = status,
                Title = status switch
                {
                    404 => "Recurso no encontrado",
                    403 => "Acceso denegado",
                    409 => "Conflicto",
                    422 => "Datos inválidos",
                    _ => "Error interno"
                },
                Detail = detail,
                Extensions =
                {
                    ["traceId"] = context.TraceIdentifier,
                    ["correlationId"] = correlationId
                }
            }, (System.Text.Json.JsonSerializerOptions?)null,
                "application/problem+json", cancellationToken);
            return true;
        }

        context.Response.StatusCode = status;
        context.Response.Redirect($"/Home/Error?correlationId={Uri.EscapeDataString(correlationId ?? "")}");
        return true;
    }
}
