using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemasDenuncias.Api.Dtos;
using SistemasDenuncias.Authorization;
using SistemasDenuncias.Exceptions;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;
using SistemasDenuncias.Services;
using SistemasDenuncias.ViewModels;

namespace SistemasDenuncias.Controllers.Api;

/// <summary>
/// API REST de denuncias. Se autentica con JWT Bearer (esquema "ApiOrCookie")
/// y reutiliza <see cref="IDenunciaService"/> para toda la lógica de negocio,
/// por lo que las reglas de autorización y el historial de estados se mantienen
/// idénticos a los de las vistas MVC. No se exponen entidades EF: solo DTOs.
/// </summary>
[ApiController]
[Route("api/denuncias")]
[Authorize]
[IgnoreAntiforgeryToken] // La API usa JWT Bearer, no cookies ni tokens antiforgery.
public sealed class DenunciasApiController : ControllerBase
{
    private readonly IDenunciaService _denuncias;
    private readonly ICiudadanoRepository _ciudadanos;
    private readonly IAdministradorRepository _administradores;
    private readonly IAuthorizationService _authorization;

    public DenunciasApiController(
        IDenunciaService denuncias,
        ICiudadanoRepository ciudadanos,
        IAdministradorRepository administradores,
        IAuthorizationService authorization)
    {
        _denuncias = denuncias;
        _ciudadanos = ciudadanos;
        _administradores = administradores;
        _authorization = authorization;
    }

    // ------------------------------------------------------------------ GET lista

    /// <summary>Lista denuncias según el rol del usuario autenticado.</summary>
    /// <remarks>
    /// Un Ciudadano solo ve las propias, un AdminArea solo las de su categoría y
    /// un AdminGeneral ve todas. Admite filtros opcionales y paginación.
    /// </remarks>
    /// <param name="estado">Filtra por estado exacto (opcional).</param>
    /// <param name="categoria">Filtra por categoría exacta (opcional).</param>
    /// <param name="pagina">Número de página (base 1; por defecto 1).</param>
    /// <param name="tamano">Elementos por página (1 a 50; por defecto 10).</param>
    /// <param name="ct">Token de cancelación de la solicitud.</param>
    /// <response code="200">Lista paginada de denuncias.</response>
    /// <response code="401">No se envió un token Bearer válido.</response>
    /// <response code="403">El usuario no tiene un rol con acceso a denuncias.</response>
    [HttpGet]
    [ProducesResponseType(typeof(ListaDenunciasResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ListaDenunciasResponse>> Listar(
        [FromQuery] string? estado,
        [FromQuery] string? categoria,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamano = 10,
        CancellationToken ct = default)
    {
        var contexto = await ResolverContextoAsync();

        ListaDenunciasViewModel lista;
        if (contexto.EsCiudadano && contexto.CiudadanoId.HasValue)
        {
            lista = await _denuncias.ListarCiudadanoAsync(
                contexto.CiudadanoId.Value, null, estado, categoria, pagina, tamano);
        }
        else if (contexto.EsAdmin)
        {
            lista = await _denuncias.ListarAdministradorAsync(
                contexto.AdministradorId, contexto.EsGeneral, contexto.CategoriaArea,
                null, estado, categoria, null, null, pagina, tamano);
        }
        else
        {
            throw new ForbiddenException("Tu cuenta no tiene permisos para listar denuncias.");
        }

        return Ok(new ListaDenunciasResponse
        {
            Items = lista.Denuncias.Select(DenunciaResumenResponse.From).ToList(),
            Pagina = lista.Paginacion.Pagina,
            Tamano = lista.Paginacion.Tamano,
            Total = lista.Paginacion.Total
        });
    }

    // ------------------------------------------------------------------ GET detalle

    /// <summary>Obtiene el detalle de una denuncia por su identificador.</summary>
    /// <param name="id">Identificador de la denuncia.</param>
    /// <param name="ct">Token de cancelación de la solicitud.</param>
    /// <response code="200">Detalle de la denuncia.</response>
    /// <response code="401">No se envió un token Bearer válido.</response>
    /// <response code="404">La denuncia no existe o el usuario no tiene acceso a ella.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(DenunciaResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DenunciaResponse>> Obtener(int id, CancellationToken ct)
    {
        var contexto = await ResolverContextoAsync();
        var denuncia = await _denuncias.ObtenerPorIdAsync(
            id, contexto.CiudadanoId, contexto.AdministradorId, contexto.EsGeneral, contexto.CategoriaArea);
        if (denuncia == null) throw new NotFoundException();

        return Ok(DenunciaResponse.From(denuncia));
    }

    // ------------------------------------------------------------------ POST crear

    /// <summary>Registra una nueva denuncia (solo rol Ciudadano).</summary>
    /// <param name="request">Datos de la denuncia.</param>
    /// <param name="ct">Token de cancelación de la solicitud.</param>
    /// <response code="201">Denuncia creada; el cuerpo incluye el recurso y la cabecera Location su URL.</response>
    /// <response code="400">Los datos enviados no cumplen las validaciones.</response>
    /// <response code="401">No se envió un token Bearer válido.</response>
    /// <response code="403">Solo los ciudadanos pueden crear denuncias por este medio.</response>
    /// <response code="422">Los datos no son válidos según las reglas de negocio.</response>
    [HttpPost]
    [Authorize(Policy = Politicas.SoloCiudadano)]
    [ProducesResponseType(typeof(DenunciaResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DenunciaResponse>> Crear(
        [FromBody] CrearDenunciaRequest request,
        CancellationToken ct)
    {
        var contexto = await ResolverContextoAsync();
        if (!contexto.CiudadanoId.HasValue)
            throw new ForbiddenException("Tu cuenta no está vinculada a un ciudadano.");

        var vm = new CrearDenunciaViewModel
        {
            Categoria = request.Categoria,
            Descripcion = request.Descripcion,
            Direccion = request.Direccion,
            DireccionAutomatica = request.DireccionAutomatica,
            Referencia = request.Referencia,
            Latitud = request.Latitud,
            Longitud = request.Longitud,
            CoordenadaAproximada = request.CoordenadaAproximada
        };

        var denuncia = await _denuncias.CrearCiudadanoAsync(contexto.CiudadanoId.Value, vm, null);
        if (denuncia == null) throw new ValidationException("No se pudo registrar la denuncia.");

        return CreatedAtAction(nameof(Obtener), new { id = denuncia.Id }, DenunciaResponse.From(denuncia));
    }

    // ------------------------------------------------------------------ PUT actualizar

    /// <summary>Actualiza los datos editables de una denuncia.</summary>
    /// <remarks>
    /// El ciudadano dueño solo puede editar mientras la denuncia esté en estado inicial;
    /// un administrador requiere permiso sobre la categoría.
    /// </remarks>
    /// <param name="id">Identificador de la denuncia.</param>
    /// <param name="request">Datos a actualizar.</param>
    /// <param name="ct">Token de cancelación de la solicitud.</param>
    /// <response code="200">Denuncia actualizada.</response>
    /// <response code="400">Los datos enviados no cumplen las validaciones.</response>
    /// <response code="401">No se envió un token Bearer válido.</response>
    /// <response code="404">La denuncia no existe o el usuario no tiene acceso a ella.</response>
    /// <response code="409">El ciudadano intenta editar una denuncia que ya no está en estado inicial.</response>
    /// <response code="422">Los datos no son válidos según las reglas de negocio.</response>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(DenunciaResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DenunciaResponse>> Actualizar(
        int id,
        [FromBody] ActualizarDenunciaRequest request,
        CancellationToken ct)
    {
        var contexto = await ResolverContextoAsync();

        var denuncia = await _denuncias.ActualizarAsync(
            id,
            request.Descripcion,
            request.Direccion,
            request.Referencia,
            request.Latitud,
            request.Longitud,
            request.CoordenadaAproximada,
            contexto.CiudadanoId,
            contexto.AdministradorId,
            contexto.EsGeneral,
            contexto.CategoriaArea,
            ct);
        if (denuncia == null) throw new NotFoundException();

        var actualizada = await _denuncias.ObtenerPorIdAsync(
            id, contexto.CiudadanoId, contexto.AdministradorId, contexto.EsGeneral, contexto.CategoriaArea);

        return Ok(DenunciaResponse.From(actualizada ?? denuncia));
    }

    // ------------------------------------------------------------------ PATCH estado

    /// <summary>Cambia el estado de una denuncia (solo administradores).</summary>
    /// <remarks>
    /// Requiere la política PuedeGestionarCategoria: AdminGeneral siempre; AdminArea
    /// solo si la categoría coincide con su área. El servicio registra el historial
    /// y la notificación al ciudadano.
    /// </remarks>
    /// <param name="id">Identificador de la denuncia.</param>
    /// <param name="request">Nuevo estado y datos opcionales (prioridad, departamento, resultado).</param>
    /// <param name="ct">Token de cancelación de la solicitud.</param>
    /// <response code="200">Estado actualizado.</response>
    /// <response code="400">Los datos enviados no cumplen las validaciones.</response>
    /// <response code="401">No se envió un token Bearer válido.</response>
    /// <response code="403">El administrador no puede gestionar esa categoría.</response>
    /// <response code="404">La denuncia no existe o no pertenece a la categoría/área del administrador.</response>
    /// <response code="422">El estado indicado no es válido o faltan datos obligatorios.</response>
    [HttpPatch("{id:int}/estado")]
    [Authorize(Policy = Politicas.SoloAdmins)]
    [ProducesResponseType(typeof(DenunciaResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DenunciaResponse>> CambiarEstado(
        int id,
        [FromBody] CambiarEstadoRequest request,
        CancellationToken ct)
    {
        var contexto = await ResolverContextoAsync();
        if (!contexto.AdministradorId.HasValue)
            throw new ForbiddenException("Tu cuenta no está vinculada a un administrador.");

        // Primero se localiza la denuncia aplicando el alcance del administrador (404 si no aplica).
        var denuncia = await _denuncias.ObtenerPorIdAsync(
            id, null, contexto.AdministradorId, contexto.EsGeneral, contexto.CategoriaArea);
        if (denuncia == null) throw new NotFoundException();

        // Después se exige la política de categoría (403 si no puede gestionarla).
        var autorizacion = await _authorization.AuthorizeAsync(
            User,
            new CategoriaResource(denuncia.Categoria),
            Politicas.PuedeGestionarCategoria);
        if (!autorizacion.Succeeded)
            throw new ForbiddenException("No puedes gestionar denuncias de esta categoría.");

        if (!EstadosDenuncia.Todos.Contains(request.Estado))
            throw new ValidationException("El estado indicado no es válido.");

        var vm = new CambiarEstadoDenunciaViewModel
        {
            Estado = request.Estado,
            Prioridad = request.Prioridad,
            Departamento = request.Departamento,
            Resultado = request.Resultado
        };

        var ok = await _denuncias.CambiarEstadoAsync(
            id, vm, contexto.AdministradorId.Value, contexto.EsGeneral, contexto.CategoriaArea);
        if (!ok)
            throw new ValidationException(
                "No se pudo cambiar el estado: revisa el estado y, si finalizas, el resultado.");

        var actualizada = await _denuncias.ObtenerPorIdAsync(
            id, null, contexto.AdministradorId, contexto.EsGeneral, contexto.CategoriaArea);
        return Ok(DenunciaResponse.From(actualizada ?? denuncia));
    }

    // ------------------------------------------------------------------ GET estado por ticket (actualización parcial cliente MVC)

    /// <summary>
    /// Devuelve el estado actual, historial y resultado de una denuncia identificada por ticket.
    /// Usado por las vistas MVC del ciudadano para actualizar la UI sin recargar la página completa.
    /// Solo el ciudadano dueño del ticket puede consultar este endpoint.
    /// </summary>
    /// <param name="ticket">Número de ticket (p. ej. DEN-2026-00042).</param>
    /// <param name="ct">Token de cancelación de la solicitud.</param>
    /// <response code="200">Estado actual, historial y resultado.</response>
    /// <response code="401">No se envió un token Bearer válido.</response>
    /// <response code="404">El ticket no existe o no pertenece al ciudadano autenticado.</response>
    [HttpGet("estado/{ticket}")]
    [Authorize(Policy = Politicas.SoloCiudadano)]
    [ProducesResponseType(typeof(EstadoTicketResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EstadoTicketResponse>> EstadoPorTicket(string ticket, CancellationToken ct)
    {
        var contexto = await ResolverContextoAsync();
        if (!contexto.CiudadanoId.HasValue)
            throw new ForbiddenException("Tu cuenta no está vinculada a un ciudadano.");

        var denuncia = await _denuncias.ObtenerPorTicketAsync(
            ticket, contexto.CiudadanoId.Value, null, false, null);
        if (denuncia == null) throw new NotFoundException();

        return Ok(new EstadoTicketResponse
        {
            Ticket = denuncia.Ticket,
            Estado = denuncia.Estado,
            Resultado = denuncia.Resultado,
            MotivoNegacion = denuncia.MotivoNegacion,
            Historial = denuncia.Historial
                .OrderBy(h => h.FechaCambio)
                .Select(h => new HistorialItemResponse
                {
                    Estado = string.IsNullOrWhiteSpace(h.EstadoNuevo) ? "Registrada" : h.EstadoNuevo,
                    Mensaje = h.Mensaje,
                    Fecha = h.FechaCambio
                })
                .ToList()
        });
    }

    // ------------------------------------------------------------------ DELETE eliminar

    /// <summary>Elimina una denuncia y sus datos relacionados (solo AdminGeneral).</summary>
    /// <param name="id">Identificador de la denuncia.</param>
    /// <param name="ct">Token de cancelación de la solicitud.</param>
    /// <response code="204">Denuncia eliminada.</response>
    /// <response code="401">No se envió un token Bearer válido.</response>
    /// <response code="403">Solo el administrador general puede eliminar denuncias.</response>
    /// <response code="404">La denuncia no existe o no es accesible para el usuario.</response>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = Politicas.SoloAdminGeneral)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Eliminar(int id, CancellationToken ct)
    {
        var contexto = await ResolverContextoAsync();
        if (!contexto.AdministradorId.HasValue)
            throw new ForbiddenException("Tu cuenta no está vinculada a un administrador.");

        var ok = await _denuncias.EliminarAsync(
            id, contexto.AdministradorId.Value, contexto.EsGeneral, contexto.CategoriaArea, ct);
        if (!ok) throw new NotFoundException();

        return NoContent();
    }

    // ------------------------------------------------------------------ Helpers

    /// <summary>Datos derivados del token JWT necesarios para autorizar y filtrar.</summary>
    private sealed record ContextoUsuario(
        bool EsCiudadano,
        bool EsAdmin,
        int? CiudadanoId,
        int? AdministradorId,
        bool EsGeneral,
        string? CategoriaArea);

    /// <summary>
    /// El JWT no incluye ciudadano_id/administrador_id (a diferencia de las cookies).
    /// Se resuelven los identificadores legados a partir del claim "dui".
    /// </summary>
    private async Task<ContextoUsuario> ResolverContextoAsync()
    {
        var dui = User.FindFirstValue("dui");
        var esGeneral = User.IsInRole(Roles.AdminGeneral);
        var esAdminArea = User.IsInRole(Roles.AdminArea);
        var esCiudadano = User.IsInRole(Roles.Ciudadano);
        var esAdmin = esGeneral || esAdminArea;

        if (esCiudadano && !esAdmin)
        {
            var ciudadano = string.IsNullOrWhiteSpace(dui)
                ? null
                : await _ciudadanos.ObtenerPorDuiAsync(dui);
            return new ContextoUsuario(true, false, ciudadano?.Id, null, false, null);
        }

        if (esAdmin)
        {
            var administrador = string.IsNullOrWhiteSpace(dui)
                ? null
                : await _administradores.ObtenerPorDuiAsync(dui);
            var categoria = esAdminArea ? User.FindFirstValue("categoria") : null;
            return new ContextoUsuario(false, true, null, administrador?.Id, esGeneral, categoria);
        }

        return new ContextoUsuario(false, false, null, null, false, null);
    }
}
