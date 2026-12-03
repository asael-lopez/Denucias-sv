using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Data;
using SistemasDenuncias.Helpers;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;

namespace SistemasDenuncias.Services;

public class DuplicadoService : IDuplicadoService
{
    private readonly ApplicationDbContext _db;
    private readonly IDenunciaRepository _denuncias;
    private readonly IAuditoriaService _auditoria;
    private readonly IEmailSender _email;
    private readonly ILogger<DuplicadoService> _logger;

    public DuplicadoService(
        ApplicationDbContext db,
        IDenunciaRepository denuncias,
        IAuditoriaService auditoria,
        IEmailSender email,
        ILogger<DuplicadoService> logger)
    {
        _db = db;
        _denuncias = denuncias;
        _auditoria = auditoria;
        _email = email;
        _logger = logger;
    }

    public async Task DetectarAsync(int denunciaId)
    {
        var origen = await _denuncias.ObtenerPorIdAsync(denunciaId);
        if (origen == null || EsEstadoExcluido(origen.Estado) || !tieneCoordenadas(origen)) return;

        var candidatas = await _denuncias.Consultar()
            .Where(x => x.Id != origen.Id &&
                        x.Categoria == origen.Categoria &&
                        x.Latitud.HasValue &&
                        x.Longitud.HasValue &&
                        x.Estado != EstadosDenuncia.Negada &&
                        x.Estado != EstadosDenuncia.Duplicada &&
                        x.Estado != EstadosDenuncia.Finalizado)
            .ToListAsync();

        foreach (var candidata in candidatas)
        {
            var resultado = CalcularCoincidencia(origen, candidata);
            if (resultado.Puntaje < 60 || resultado.DistanciaMetros > 200) continue;

            var ids = OrdenarPorAntiguedad(origen, candidata);
            var yaExiste = await _db.ParesDuplicados.AnyAsync(x =>
                x.DenunciaAId == ids.a.Id &&
                x.DenunciaBId == ids.b.Id &&
                (x.Estado == EstadosParDuplicado.Pendiente ||
                 x.Estado == EstadosParDuplicado.Duplicado ||
                 x.Estado == EstadosParDuplicado.Separadas));
            if (yaExiste) continue;

            _db.ParesDuplicados.Add(new ParDuplicado
            {
                DenunciaAId = ids.a.Id,
                DenunciaBId = ids.b.Id,
                Puntaje = resultado.Puntaje,
                DistanciaMetros = resultado.DistanciaMetros,
                Estado = EstadosParDuplicado.Pendiente,
                FechaDeteccion = DateTime.UtcNow,
                Origen = OrigenParDuplicado.Automatico
            });
        }

        await _db.SaveChangesAsync();
    }

    public async Task<ResultadoDuplicado> EnviarAZonaDuplicadosAsync(int denunciaId, int adminActual)
    {
        var origen = await _denuncias.ObtenerPorIdAsync(denunciaId);
        if (origen == null || EsEstadoExcluido(origen.Estado) || !tieneCoordenadas(origen))
            return new ResultadoDuplicado("SinCoincidencias");

        var candidatas = await _denuncias.Consultar()
            .Where(x => x.Id != origen.Id &&
                        x.Categoria == origen.Categoria &&
                        x.Latitud.HasValue &&
                        x.Longitud.HasValue &&
                        x.Estado != EstadosDenuncia.Negada &&
                        x.Estado != EstadosDenuncia.Duplicada &&
                        x.Estado != EstadosDenuncia.Finalizado)
            .ToListAsync();

        var mejorPuntaje = 39;
        Denuncia? mejorCandidata = null;
        Coincidencia mejorCoincidencia = default;

        foreach (var candidata in candidatas)
        {
            var coincidencia = CalcularCoincidencia(origen, candidata);
            if (coincidencia.Puntaje >= 40 &&
                coincidencia.Puntaje > mejorPuntaje &&
                coincidencia.DistanciaMetros <= 200)
            {
                mejorPuntaje = coincidencia.Puntaje;
                mejorCandidata = candidata;
                mejorCoincidencia = coincidencia;
            }
        }

        if (mejorCandidata == null) return new ResultadoDuplicado("SinCoincidencias");

        var ids = OrdenarPorAntiguedad(origen, mejorCandidata);
        var existente = await _db.ParesDuplicados.FirstOrDefaultAsync(x =>
            x.DenunciaAId == ids.a.Id && x.DenunciaBId == ids.b.Id);

        if (existente != null)
        {
            if (existente.Estado == EstadosParDuplicado.Pendiente)
                return new ResultadoDuplicado("YaEnZona", existente);
            return new ResultadoDuplicado("SinCoincidencias");
        }

        var par = new ParDuplicado
        {
            DenunciaAId = ids.a.Id,
            DenunciaBId = ids.b.Id,
            Puntaje = mejorCoincidencia.Puntaje,
            DistanciaMetros = mejorCoincidencia.DistanciaMetros,
            Estado = EstadosParDuplicado.Pendiente,
            FechaDeteccion = DateTime.UtcNow,
            Origen = OrigenParDuplicado.Manual
        };
        _db.ParesDuplicados.Add(par);
        await _db.SaveChangesAsync();
        return new ResultadoDuplicado("Creado", par);
    }

    public async Task<ResultadoDuplicado> ResolverComoDuplicadoAsync(int parId, int adminActual)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        var par = await _db.ParesDuplicados
            .Include(x => x.DenunciaA)
            .Include(x => x.DenunciaB)
            .FirstOrDefaultAsync(x => x.Id == parId);

        if (par == null) return new ResultadoDuplicado("NoEncontrado");
        if (par.Estado != EstadosParDuplicado.Pendiente)
            return new ResultadoDuplicado("YaResuelto");

        var principal = par.DenunciaA;
        var duplicada = par.DenunciaB;
        var anteriorDuplicada = duplicada.Estado;

        duplicada.EsDuplicado = true;
        duplicada.Estado = EstadosDenuncia.Duplicada;
        duplicada.DenunciaPrincipalId = principal.Id;
        duplicada.DenunciaOriginalId = principal.Id;
        duplicada.FechaActualizacion = DateTime.UtcNow;

        var prioridadHerencia = PrioridadNumero(duplicada.Prioridad);
        if (prioridadHerencia > PrioridadNumero(principal.Prioridad))
            principal.Prioridad = duplicada.Prioridad;

        _db.HistorialEstados.Add(new HistorialEstado
        {
            DenunciaId = duplicada.Id,
            AdministradorId = adminActual,
            EstadoAnterior = anteriorDuplicada,
            EstadoNuevo = EstadosDenuncia.Duplicada,
            Mensaje = $"Marcada como duplicada del caso {principal.Ticket}.",
            FechaCambio = DateTime.UtcNow
        });
        _db.HistorialEstados.Add(new HistorialEstado
        {
            DenunciaId = principal.Id,
            AdministradorId = adminActual,
            EstadoAnterior = principal.Estado,
            EstadoNuevo = principal.Estado,
            Mensaje = $"Se vinculó el reporte duplicado {duplicada.Ticket}.",
            FechaCambio = DateTime.UtcNow
        });

        par.Estado = EstadosParDuplicado.Duplicado;
        par.ResueltoPorAdminId = adminActual;
        par.FechaResolucion = DateTime.UtcNow;

        if (duplicada.CiudadanoId.HasValue)
        {
            _db.Notificaciones.Add(new Notificacion
            {
                CiudadanoId = duplicada.CiudadanoId.Value,
                DenunciaId = duplicada.Id,
                Tipo = TiposNotificacion.Duplicada,
                Titulo = "Tu reporte fue vinculado",
                Mensaje = $"Tu reporte fue vinculado al caso {principal.Ticket} que ya está en atención. Recibirás las actualizaciones de ese caso.",
                Fecha = DateTime.UtcNow
            });
        }
        if (principal.CiudadanoId.HasValue &&
            principal.CiudadanoId != duplicada.CiudadanoId)
        {
            _db.Notificaciones.Add(new Notificacion
            {
                CiudadanoId = principal.CiudadanoId.Value,
                DenunciaId = principal.Id,
                Tipo = TiposNotificacion.EstadoCambiado,
                Titulo = "Se vinculó un reporte a tu caso",
                Mensaje = $"El reporte {duplicada.Ticket} fue vinculado a tu caso {principal.Ticket}.",
                Fecha = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await RegistrarAuditoriaAsync("resolver_duplicado", par.Id, adminActual, "Duplicado");

        if (duplicada.CiudadanoId.HasValue)
        {
            var ciudadano = await _db.Ciudadanos.FindAsync(duplicada.CiudadanoId.Value);
            if (ciudadano != null)
            {
                try
                {
                    await _email.EnviarAsync(
                        ciudadano.Correo,
                        "Reporte vinculado",
                        $"Tu reporte {duplicada.Ticket} fue vinculado al caso {principal.Ticket}.");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        ex,
                        "No se pudo enviar el correo de notificación para la denuncia duplicada {DenunciaId}.",
                        duplicada.Id);
                }
            }
        }

        return new ResultadoDuplicado("Resuelto", par);
    }

    public async Task<ResultadoDuplicado> MantenerSeparadasAsync(int parId, int adminActual)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        var par = await _db.ParesDuplicados
            .Include(x => x.DenunciaA)
            .Include(x => x.DenunciaB)
            .FirstOrDefaultAsync(x => x.Id == parId);

        if (par == null) return new ResultadoDuplicado("NoEncontrado");
        if (par.Estado != EstadosParDuplicado.Pendiente)
            return new ResultadoDuplicado("YaResuelto");

        par.Estado = EstadosParDuplicado.Separadas;
        par.ResueltoPorAdminId = adminActual;
        par.FechaResolucion = DateTime.UtcNow;

        var ciudadanosNotificados = new HashSet<int>();
        foreach (var denuncia in new[] { par.DenunciaA, par.DenunciaB })
        {
            _db.HistorialEstados.Add(new HistorialEstado
            {
                DenunciaId = denuncia.Id,
                AdministradorId = adminActual,
                EstadoAnterior = denuncia.Estado,
                EstadoNuevo = denuncia.Estado,
                Mensaje = "Se confirmó que los reportes son casos separados.",
                FechaCambio = DateTime.UtcNow
            });
            if (denuncia.CiudadanoId.HasValue &&
                ciudadanosNotificados.Add(denuncia.CiudadanoId.Value))
            {
                _db.Notificaciones.Add(new Notificacion
                {
                    CiudadanoId = denuncia.CiudadanoId.Value,
                    DenunciaId = denuncia.Id,
                    Tipo = TiposNotificacion.EstadoCambiado,
                    Titulo = "Revisión de reportes similares",
                    Mensaje = $"Los reportes {par.DenunciaA.Ticket} y {par.DenunciaB.Ticket} se atenderán por separado.",
                    Fecha = DateTime.UtcNow
                });
            }
        }

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        await RegistrarAuditoriaAsync("resolver_duplicado", par.Id, adminActual, "Separadas");
        return new ResultadoDuplicado("Resuelto", par);
    }

    public async Task<IReadOnlyList<ParDuplicado>> ListarPendientesAsync(
        bool esGeneral, string? categoriaArea, int pagina = 1, int tamano = 20)
    {
        var query = AplicarAutorizacion(_db.ParesDuplicados
            .Include(x => x.DenunciaA).ThenInclude(x => x.Evidencias)
            .Include(x => x.DenunciaB).ThenInclude(x => x.Evidencias),
            esGeneral, categoriaArea)
            .Where(x => x.Estado == EstadosParDuplicado.Pendiente);

        pagina = Math.Max(pagina, 1);
        tamano = Math.Clamp(tamano, 1, 50);
        return await query
            .OrderBy(x => x.DenunciaA.FechaCreacion)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToListAsync();
    }

    public async Task<ParDuplicado?> ObtenerParAutorizadoAsync(int parId, bool esGeneral, string? categoriaArea)
    {
        return await AplicarAutorizacion(_db.ParesDuplicados
            .Include(x => x.DenunciaA).ThenInclude(x => x.Evidencias)
            .Include(x => x.DenunciaB).ThenInclude(x => x.Evidencias),
            esGeneral, categoriaArea)
            .FirstOrDefaultAsync(x => x.Id == parId);
    }

    public Task<int> ContarPendientesAsync(bool esGeneral, string? categoriaArea) =>
        AplicarAutorizacion(_db.ParesDuplicados, esGeneral, categoriaArea)
            .CountAsync(x => x.Estado == EstadosParDuplicado.Pendiente);

    private IQueryable<ParDuplicado> AplicarAutorizacion(
        IQueryable<ParDuplicado> query, bool esGeneral, string? categoriaArea)
    {
        if (esGeneral) return query;
        if (string.IsNullOrWhiteSpace(categoriaArea))
            return query.Where(x => false);
        return query.Where(x =>
            x.DenunciaA.Categoria == categoriaArea ||
            x.DenunciaB.Categoria == categoriaArea);
    }

    private async Task RegistrarAuditoriaAsync(
        string accion, int parId, int adminActual, string decision)
    {
        await _auditoria.RegistrarAsync(
            accion,
            "ParDuplicado",
            $"{parId}:{decision}",
            adminActual,
            null,
            "servidor");
    }

    private Coincidencia CalcularCoincidencia(Denuncia a, Denuncia b)
    {
        var distancia = GeoHelper.DistanciaMetros(
            (double)a.Latitud!.Value,
            (double)a.Longitud!.Value,
            (double)b.Latitud!.Value,
            (double)b.Longitud!.Value);

        var proximidad = distancia <= 80
            ? 40
            : distancia >= 200
                ? 0
                : (int)Math.Round(40d * (200d - distancia) / 120d);

        var diferenciaDias = Math.Abs((a.FechaCreacion.Date - b.FechaCreacion.Date).TotalDays);
        var tiempo = diferenciaDias >= 7
            ? 0
            : (int)Math.Round(10d * (7d - diferenciaDias) / 7d);
        if (diferenciaDias == 0) tiempo = 10;

        var palabrasA = NormalizarPalabras(a.Descripcion);
        var palabrasB = NormalizarPalabras(b.Descripcion);
        var comunes = palabrasA.Intersect(palabrasB).Count();
        var texto = palabrasA.Count == 0 || palabrasB.Count == 0
            ? 0
            : (int)Math.Round(10d * comunes / (double)Math.Min(palabrasA.Count, palabrasB.Count));

        return new Coincidencia(40 + proximidad + tiempo + texto, distancia);
    }

    private static HashSet<string> NormalizarPalabras(string texto)
    {
        var descompuesto = texto.Normalize(NormalizationForm.FormD);
        var chars = descompuesto
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray();
        var limpio = new string(chars).ToLowerInvariant();
        return limpio
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim(',', '.', ';', ':', '!', '?', '¡', '¿'))
            .Where(x => x.Length >= 3)
            .ToHashSet();
    }

    private static bool tieneCoordenadas(Denuncia denuncia) =>
        denuncia.Latitud.HasValue && denuncia.Longitud.HasValue;

    private static bool EsEstadoExcluido(string estado) =>
        estado is EstadosDenuncia.Negada or EstadosDenuncia.Duplicada or EstadosDenuncia.Finalizado;

    private static (Denuncia a, Denuncia b) OrdenarPorAntiguedad(Denuncia a, Denuncia b)
    {
        if (a.FechaCreacion != b.FechaCreacion)
            return a.FechaCreacion < b.FechaCreacion ? (a, b) : (b, a);
        return a.Id < b.Id ? (a, b) : (b, a);
    }

    private static int PrioridadNumero(string prioridad) => prioridad switch
    {
        PrioridadesDenuncia.SuperUrgente => 3,
        PrioridadesDenuncia.Urgente => 2,
        _ => 1
    };

    private readonly record struct Coincidencia(int Puntaje, double DistanciaMetros);
}
