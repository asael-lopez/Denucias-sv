using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;
using SistemasDenuncias.ViewModels.Api;

namespace SistemasDenuncias.Services;

public sealed record ResultadoDenuncia(Denuncia? Denuncia, string? Error, int StatusCode)
{
    public bool Exito => StatusCode < 400;
}

public interface IDenunciaService
{
    Task<IReadOnlyList<Denuncia>> ListarAsync(int? ciudadanoId, string? categoriaAdmin, CancellationToken cancellationToken);
    Task<Denuncia?> ObtenerAsync(int id, CancellationToken cancellationToken);
    Task<Denuncia?> ObtenerPorTicketAsync(string ticket, CancellationToken cancellationToken);
    Task<ResultadoDenuncia> CrearAsync(CrearDenunciaRequest request, int? ciudadanoId, int? administradorId,
        string actorNombre, string? categoriaAdmin, CancellationToken cancellationToken);
    Task<ResultadoDenuncia> ActualizarAsync(int id, ActualizarDenunciaRequest request, int administradorId,
        string actorNombre, string? categoriaAdmin, CancellationToken cancellationToken);
    Task<ResultadoDenuncia> EliminarAsync(int id, int administradorId, string actorNombre, CancellationToken cancellationToken);
    Task<ResultadoDenuncia> MarcarDuplicadaAsync(int originalId, int duplicadaId, int administradorId,
        CancellationToken cancellationToken);
}

public class DenunciaService : IDenunciaService
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<DenunciaService> _logger;

    public DenunciaService(ApplicationDbContext db, ILogger<DenunciaService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<IReadOnlyList<Denuncia>> ListarAsync(
        int? ciudadanoId,
        string? categoriaAdmin,
        CancellationToken cancellationToken)
    {
        var query = ConsultaDenuncias(includeDetails: false);
        if (ciudadanoId.HasValue)
            query = query.Where(d => d.CiudadanoId == ciudadanoId.Value);
        else if (!string.IsNullOrWhiteSpace(categoriaAdmin))
            query = query.Where(d => d.Categoria!.Nombre == categoriaAdmin);

        return await query.OrderByDescending(d => d.FechaCreacion).ToListAsync(cancellationToken);
    }

    public Task<Denuncia?> ObtenerAsync(int id, CancellationToken cancellationToken) =>
        ConsultaDenuncias().FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    public Task<Denuncia?> ObtenerPorTicketAsync(string ticket, CancellationToken cancellationToken) =>
        ConsultaDenuncias().FirstOrDefaultAsync(d => d.Ticket == ticket, cancellationToken);

    public async Task<ResultadoDenuncia> CrearAsync(
        CrearDenunciaRequest request,
        int? ciudadanoId,
        int? administradorId,
        string actorNombre,
        string? categoriaAdmin,
        CancellationToken cancellationToken)
    {
        var description = request.Descripcion?.Trim() ?? string.Empty;
        var address = request.Direccion?.Trim() ?? string.Empty;
        if (description.Length is < 10 or > 500 || address.Length is < 5 or > 180)
            return Error("La descripción debe tener de 10 a 500 caracteres y la dirección de 5 a 180.", StatusCodes.Status422UnprocessableEntity);
        if (request.Latitud.HasValue != request.Longitud.HasValue)
            return Error("Las coordenadas de latitud y longitud deben enviarse juntas.", StatusCodes.Status422UnprocessableEntity);
        if (ciudadanoId.HasValue && request.PrioridadId.HasValue)
            return Error("La prioridad de una denuncia ciudadana la determina la administración.", StatusCodes.Status403Forbidden);

        var categoria = await _db.Categorias.FirstOrDefaultAsync(
            c => c.Id == request.CategoriaId && c.Activo, cancellationToken);
        if (categoria == null)
            return Error("La categoría seleccionada no existe o está inactiva.", StatusCodes.Status422UnprocessableEntity);
        if (!string.IsNullOrWhiteSpace(categoriaAdmin)
            && !string.Equals(categoria.Nombre, categoriaAdmin, StringComparison.OrdinalIgnoreCase))
            return Error("Tu cuenta solo puede registrar denuncias de su categoría asignada.", StatusCodes.Status403Forbidden);

        var estado = await _db.Estados.Where(e => e.Activo).OrderBy(e => e.Orden).FirstOrDefaultAsync(cancellationToken);
        var prioridad = request.PrioridadId.HasValue
            ? await _db.Prioridades.FirstOrDefaultAsync(
                p => p.Id == request.PrioridadId.Value && p.Activo, cancellationToken)
            : await _db.Prioridades.Where(p => p.Activo).OrderBy(p => p.Nivel).FirstOrDefaultAsync(cancellationToken);
        if (estado == null || prioridad == null)
            return Error("No hay estados o prioridades activos para registrar la denuncia.", StatusCodes.Status409Conflict);

        var ticket = await GenerarTicketAsync(cancellationToken);
        var denuncia = new Denuncia
        {
            Ticket = ticket,
            CiudadanoId = ciudadanoId,
            CategoriaId = categoria.Id,
            EstadoId = estado.Id,
            PrioridadId = prioridad.Id,
            Descripcion = description,
            Direccion = address,
            Referencia = NormalizarOpcional(request.Referencia),
            Latitud = request.Latitud,
            Longitud = request.Longitud,
            FechaCreacion = DateTime.UtcNow,
            FechaActualizacion = DateTime.UtcNow
        };
        denuncia.Historial.Add(new HistorialDenuncia
        {
            EstadoId = estado.Id,
            CiudadanoId = ciudadanoId,
            AdministradorId = administradorId,
            Tipo = "creacion",
            Detalle = "Denuncia registrada.",
            ActorNombre = actorNombre,
            Fecha = DateTime.UtcNow
        });

        _db.Denuncias.Add(denuncia);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "No se pudo persistir la denuncia con ticket {Ticket}.", ticket);
            return Error("No se pudo guardar la denuncia. Intenta de nuevo.", StatusCodes.Status409Conflict);
        }

        return new(await ObtenerAsync(denuncia.Id, cancellationToken), null, StatusCodes.Status201Created);
    }

    public async Task<ResultadoDenuncia> ActualizarAsync(
        int id,
        ActualizarDenunciaRequest request,
        int administradorId,
        string actorNombre,
        string? categoriaAdmin,
        CancellationToken cancellationToken)
    {
        var denuncia = await ConsultaDenuncias(tracked: true).FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (denuncia == null) return Error("No se encontró la denuncia.", StatusCodes.Status404NotFound);
        if (!string.IsNullOrWhiteSpace(categoriaAdmin)
            && !string.Equals(denuncia.Categoria?.Nombre, categoriaAdmin, StringComparison.OrdinalIgnoreCase))
            return Error("No tienes permiso para modificar denuncias de otra categoría.", StatusCodes.Status403Forbidden);

        var estado = await _db.Estados.FirstOrDefaultAsync(e => e.Id == request.EstadoId && e.Activo, cancellationToken);
        var prioridad = await _db.Prioridades.FirstOrDefaultAsync(p => p.Id == request.PrioridadId && p.Activo, cancellationToken);
        var departamento = request.DepartamentoId.HasValue
            ? await _db.Departamentos.FirstOrDefaultAsync(d => d.Id == request.DepartamentoId && d.Activo, cancellationToken)
            : null;
        if (estado == null || prioridad == null || (request.DepartamentoId.HasValue && departamento == null))
            return Error("El estado, prioridad o departamento seleccionado no existe o está inactivo.", StatusCodes.Status422UnprocessableEntity);
        if (estado.EsFinal && string.IsNullOrWhiteSpace(request.Resultado))
            return Error("Es necesario registrar el resultado antes de finalizar la denuncia.", StatusCodes.Status422UnprocessableEntity);

        var now = DateTime.UtcNow;
        AddHistoryIfChanged(denuncia, "estado", denuncia.EstadoId != estado.Id, estado.Id, prioridad.Id,
            departamento?.Id, administradorId, actorNombre, request.Comentario ?? $"Estado actualizado a {estado.Nombre}.", now);
        AddHistoryIfChanged(denuncia, "prioridad", denuncia.PrioridadId != prioridad.Id, estado.Id, prioridad.Id,
            departamento?.Id, administradorId, actorNombre, $"Prioridad actualizada a {prioridad.Nombre}.", now);
        AddHistoryIfChanged(denuncia, "departamento", denuncia.DepartamentoId != departamento?.Id, estado.Id, prioridad.Id,
            departamento?.Id, administradorId, actorNombre, $"Departamento actualizado a {departamento?.Nombre ?? "Sin asignar"}.", now);

        var resultado = NormalizarOpcional(request.Resultado);
        if (!string.Equals(denuncia.Resultado, resultado, StringComparison.Ordinal))
        {
            denuncia.Historial.Add(new HistorialDenuncia
            {
                EstadoId = estado.Id,
                PrioridadId = prioridad.Id,
                DepartamentoId = departamento?.Id,
                AdministradorId = administradorId,
                Tipo = "resultado",
                Detalle = string.IsNullOrWhiteSpace(resultado) ? "Resultado eliminado." : "Resultado de atención actualizado.",
                ActorNombre = actorNombre,
                Fecha = now
            });
        }

        denuncia.EstadoId = estado.Id;
        denuncia.PrioridadId = prioridad.Id;
        denuncia.DepartamentoId = departamento?.Id;
        denuncia.Resultado = resultado;
        denuncia.FechaActualizacion = now;
        await _db.SaveChangesAsync(cancellationToken);
        return new(await ObtenerAsync(id, cancellationToken), null, StatusCodes.Status200OK);
    }

    public async Task<ResultadoDenuncia> EliminarAsync(
        int id,
        int administradorId,
        string actorNombre,
        CancellationToken cancellationToken)
    {
        var denuncia = await _db.Denuncias.FirstOrDefaultAsync(d => d.Id == id && !d.Eliminada, cancellationToken);
        if (denuncia == null) return Error("No se encontró la denuncia.", StatusCodes.Status404NotFound);

        var now = DateTime.UtcNow;
        denuncia.Eliminada = true;
        denuncia.FechaEliminacion = now;
        denuncia.FechaActualizacion = now;
        _db.HistorialDenuncias.Add(new HistorialDenuncia
        {
            DenunciaId = id,
            AdministradorId = administradorId,
            Tipo = "eliminacion",
            Detalle = "Denuncia retirada del listado activo.",
            ActorNombre = actorNombre,
            Fecha = now
        });
        await _db.SaveChangesAsync(cancellationToken);

        return new(null, null, StatusCodes.Status204NoContent);
    }

    public async Task<ResultadoDenuncia> MarcarDuplicadaAsync(
        int originalId,
        int duplicadaId,
        int administradorId,
        CancellationToken cancellationToken)
    {
        if (originalId == duplicadaId)
            return Error("Una denuncia no puede duplicarse a sí misma.", StatusCodes.Status422UnprocessableEntity);

        var original = await _db.Denuncias.FirstOrDefaultAsync(d => d.Id == originalId, cancellationToken);
        var duplicada = await _db.Denuncias.FirstOrDefaultAsync(d => d.Id == duplicadaId, cancellationToken);
        if (original == null || duplicada == null)
            return Error("No se encontraron ambas denuncias.", StatusCodes.Status404NotFound);
        if (await _db.DenunciasDuplicadas.AnyAsync(
                d => (d.DenunciaOriginalId == originalId && d.DenunciaDuplicadaId == duplicadaId)
                    || (d.DenunciaOriginalId == duplicadaId && d.DenunciaDuplicadaId == originalId),
                cancellationToken))
            return Error("Las denuncias ya están relacionadas como duplicadas.", StatusCodes.Status409Conflict);

        _db.DenunciasDuplicadas.Add(new DenunciaDuplicada
        {
            DenunciaOriginalId = originalId,
            DenunciaDuplicadaId = duplicadaId,
            AdministradorId = administradorId,
            Fecha = DateTime.UtcNow
        });
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "No se pudo registrar la relación de duplicidad {OriginalId}/{DuplicadaId}.", originalId, duplicadaId);
            return Error("La relación de duplicidad no es válida o ya existe.", StatusCodes.Status409Conflict);
        }

        return new(await ObtenerAsync(originalId, cancellationToken), null, StatusCodes.Status201Created);
    }

    private IQueryable<Denuncia> ConsultaDenuncias(bool tracked = false, bool includeDetails = true)
    {
        IQueryable<Denuncia> query = tracked ? _db.Denuncias : _db.Denuncias.AsNoTracking();
        query = query.Where(d => !d.Eliminada)
            .Include(d => d.Categoria)
            .Include(d => d.Estado)
            .Include(d => d.Prioridad)
            .Include(d => d.Departamento)
            .Include(d => d.Ciudadano);
        if (includeDetails)
        {
            query = query
                .Include(d => d.Historial.OrderByDescending(h => h.Fecha))
                    .ThenInclude(h => h.Estado)
                .Include(d => d.Evidencias.OrderBy(e => e.Fecha))
                .AsSplitQuery();
        }
        return query;
    }

    private async Task<string> GenerarTicketAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var suffix = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
            var ticket = $"SOY-{DateTime.UtcNow.Year}-{suffix}";
            if (!await _db.Denuncias.AnyAsync(d => d.Ticket == ticket, cancellationToken))
                return ticket;
        }
        throw new InvalidOperationException("No se pudo reservar un ticket único para la denuncia.");
    }

    private static void AddHistoryIfChanged(
        Denuncia denuncia,
        string type,
        bool changed,
        int stateId,
        int priorityId,
        int? departmentId,
        int administratorId,
        string actorName,
        string detail,
        DateTime now)
    {
        if (!changed) return;
        denuncia.Historial.Add(new HistorialDenuncia
        {
            EstadoId = stateId,
            PrioridadId = priorityId,
            DepartamentoId = departmentId,
            AdministradorId = administratorId,
            Tipo = type,
            Detalle = detail.Trim(),
            ActorNombre = actorName,
            Fecha = now
        });
    }

    private static string? NormalizarOpcional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ResultadoDenuncia Error(string message, int statusCode) =>
        new(null, message, statusCode);
}
