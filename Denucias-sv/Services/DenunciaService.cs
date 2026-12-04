using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Data;
using SistemasDenuncias.Exceptions;
using SistemasDenuncias.Helpers;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;
using SistemasDenuncias.ViewModels;

namespace SistemasDenuncias.Services;

public class DenunciaService : IDenunciaService
{
    private readonly IDenunciaRepository _denuncias;
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly IDuplicadoService _duplicados;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DenunciaService> _logger;

    public DenunciaService(
        IDenunciaRepository denuncias,
        ApplicationDbContext db,
        IWebHostEnvironment env,
        IDuplicadoService duplicados,
        IConfiguration configuration,
        ILogger<DenunciaService> logger)
    {
        _denuncias = denuncias;
        _db = db;
        _env = env;
        _duplicados = duplicados;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<Denuncia?> CrearCiudadanoAsync(int ciudadanoId, CrearDenunciaViewModel vm, IFormFile? foto)
    {
        var denuncia = await CrearBaseAsync(vm);
        denuncia.CiudadanoId = ciudadanoId;
        return await GuardarConEvidenciaAsync(denuncia, foto);
    }

    public async Task<Denuncia?> CrearAdministradorAsync(int administradorId, CrearDenunciaViewModel vm, IFormFile? foto)
    {
        var denuncia = await CrearBaseAsync(vm);
        denuncia.CreadaPorAdministradorId = administradorId;
        return await GuardarConEvidenciaAsync(denuncia, foto);
    }

    private async Task<Denuncia> CrearBaseAsync(CrearDenunciaViewModel vm)
    {
        var categoria = (vm.Categoria ?? "").Trim();
        if (!CategoriasDenuncia.Todas.Contains(categoria)) throw new ValidationException("Categoría inválida.");
        var descripcion = (vm.Descripcion ?? "").Trim();
        var direccion = (vm.Direccion ?? "").Trim();
        if (descripcion.Length is < 1 or > 500) throw new ValidationException("Descripción inválida.");
        if (direccion.Length is < 1 or > 180) throw new ValidationException("Dirección inválida.");

        var prioridad = PrioridadesDenuncia.Todas.Contains(vm.Prioridad ?? "")
            ? vm.Prioridad!
            : PrioridadesDenuncia.Comun;

        return new Denuncia
        {
            Ticket = await GenerarTicketAsync(),
            Categoria = categoria,
            Descripcion = descripcion,
            Direccion = direccion,
            DireccionAutomatica = string.IsNullOrWhiteSpace(vm.DireccionAutomatica)
                ? null
                : vm.DireccionAutomatica.Trim(),
            Referencia = string.IsNullOrWhiteSpace(vm.Referencia) ? null : vm.Referencia.Trim(),
            Latitud = vm.Latitud,
            Longitud = vm.Longitud,
            CoordenadaAproximada = vm.CoordenadaAproximada,
            Estado = EstadosDenuncia.Recibido,
            Prioridad = prioridad,
            FechaCreacion = DateTime.UtcNow
        };
    }

    private async Task<Denuncia> GuardarConEvidenciaAsync(Denuncia denuncia, IFormFile? foto)
    {
        var extension = await ValidarFotoAsync(foto);
        var rutaFisica = (string?)null;
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            _db.Denuncias.Add(denuncia);
            await _db.SaveChangesAsync();

            if (extension != null && foto != null)
            {
                if (string.IsNullOrWhiteSpace(_env.WebRootPath))
                    throw new InvalidOperationException("No está configurada la carpeta pública para evidencias.");

                var carpeta = Path.Combine(_env.WebRootPath, "uploads", "denuncias");
                Directory.CreateDirectory(carpeta);
                var nombre = $"{denuncia.Id}-{Guid.NewGuid():N}{extension}";
                rutaFisica = Path.Combine(carpeta, nombre);
                await using var stream = File.Create(rutaFisica);
                await foto.CopyToAsync(stream);

                _db.Evidencias.Add(new Evidencia
                {
                    DenunciaId = denuncia.Id,
                    NombreArchivo = Path.GetFileName(foto.FileName),
                    RutaArchivo = $"/uploads/denuncias/{nombre}",
                    ContentType = foto.ContentType,
                    Tamano = foto.Length
                });
            }

            _db.HistorialEstados.Add(new HistorialEstado
            {
                DenunciaId = denuncia.Id,
                EstadoAnterior = "",
                EstadoNuevo = EstadosDenuncia.Recibido,
                Mensaje = "La denuncia fue registrada correctamente.",
                FechaCambio = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch
        {
            await tx.RollbackAsync();
            if (rutaFisica != null && File.Exists(rutaFisica))
            {
                try
                {
                    File.Delete(rutaFisica);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "No se pudo eliminar la evidencia temporal {Ruta}.", rutaFisica);
                }
            }
            throw;
        }

        await _duplicados.DetectarAsync(denuncia.Id);
        return (await _denuncias.ObtenerPorIdAsync(denuncia.Id))!;
    }

    private async Task<string?> ValidarFotoAsync(IFormFile? foto)
    {
        if (foto == null || foto.Length == 0) return null;

        var limiteMb = Math.Clamp(_configuration.GetValue("Evidencias:MaximoMegabytes", 10), 1, 10);
        if (foto.Length > limiteMb * 1024L * 1024L)
            throw new ValidationException($"La fotografía supera los {limiteMb} MB.");

        var extension = Path.GetExtension(foto.FileName).ToLowerInvariant();
        if (foto.ContentType is not ("image/jpeg" or "image/png"))
            throw new ValidationException("Solo se permiten imágenes JPG o PNG.");
        if (extension is not (".jpg" or ".jpeg" or ".png"))
            throw new ValidationException("Solo se permiten archivos JPG o PNG.");

        await using var signatureStream = foto.OpenReadStream();
        var firma = new byte[8];
        var leidos = await signatureStream.ReadAsync(firma.AsMemory(0, firma.Length));
        var firmaJpeg = leidos >= 3 &&
            firma[0] == 0xFF && firma[1] == 0xD8 && firma[2] == 0xFF;
        var firmaPng = leidos >= 8 &&
            firma[0] == 0x89 && firma[1] == 0x50 && firma[2] == 0x4E &&
            firma[3] == 0x47 && firma[4] == 0x0D && firma[5] == 0x0A &&
            firma[6] == 0x1A && firma[7] == 0x0A;
        if (!firmaJpeg && !firmaPng)
            throw new ValidationException("El archivo no contiene una imagen válida.");

        return extension;
    }

    private async Task<string> GenerarTicketAsync()
    {
        var año = DateTime.UtcNow.Year;
        for (var i = 0; i < 20; i++)
        {
            var ultimo = await _db.Denuncias
                .Where(x => x.Ticket.StartsWith($"SOY-{año}-"))
                .OrderByDescending(x => x.Ticket)
                .Select(x => x.Ticket)
                .FirstOrDefaultAsync();

            var secuencia = 1;
            if (ultimo != null && ultimo.Length >= 6)
            {
                var parte = ultimo[(ultimo.LastIndexOf('-') + 1)..];
                if (int.TryParse(parte, out var actual)) secuencia = actual + 1;
            }

            var ticket = $"SOY-{año}-{secuencia:D6}";
            if (!await _denuncias.ExisteTicketAsync(ticket)) return ticket;
        }
        throw new InvalidOperationException("No se pudo generar un ticket único.");
    }

    public async Task<HomeCiudadanoViewModel> HomeCiudadanoAsync(int ciudadanoId, string? ticketBuscado)
    {
        var vm = new HomeCiudadanoViewModel
        {
            Recientes = await _denuncias.Consultar()
                .Where(x => x.CiudadanoId == ciudadanoId)
                .OrderByDescending(x => x.FechaCreacion)
                .Take(5)
                .ToListAsync()
        };

        var desde = DateTime.UtcNow.AddDays(-7);
        vm.ResueltosUltimaSemana = await _denuncias.Consultar()
            .CountAsync(x => x.Estado == EstadosDenuncia.Finalizado &&
                             (x.FechaActualizacion ?? x.FechaCreacion) >= desde);

        if (!string.IsNullOrWhiteSpace(ticketBuscado))
        {
            var ticket = ticketBuscado.Trim();
            vm.BusquedaTicket = ticket;
            var denuncia = await _denuncias.Consultar()
                .FirstOrDefaultAsync(x => x.Ticket == ticket && x.CiudadanoId == ciudadanoId);
            if (denuncia != null) vm.TicketEncontrado = denuncia.Ticket;
            else vm.ErrorTicket = $"No encontramos el ticket \"{ticket}\" entre tus denuncias. Verifica el número e inténtalo de nuevo.";
        }

        return vm;
    }

    public async Task<ListaDenunciasViewModel> ListarCiudadanoAsync(
        int ciudadanoId, string? busqueda, string? estado, string? categoria, int pagina, int tamano)
    {
        var query = _denuncias.Consultar().Where(x => x.CiudadanoId == ciudadanoId);
        query = AplicarFiltros(query, busqueda, estado, categoria, null);
        var vm = await ConstruirListaAsync(query, busqueda, estado, categoria, null, null, pagina, tamano);
        var categorias = await _denuncias.Consultar()
            .Select(x => x.Categoria)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync();
        if (!string.IsNullOrWhiteSpace(categoria) && !categorias.Contains(categoria))
            categorias.Add(categoria);
        vm.Categorias = categorias;
        return vm;
    }

    public async Task<ListaDenunciasViewModel> ListarAdministradorAsync(
        int? administradorId,
        bool esGeneral,
        string? categoriaArea,
        string? busqueda,
        string? estado,
        string? categoria,
        string? prioridad,
        DateTime? fecha,
        int pagina,
        int tamano)
    {
        var query = _denuncias.Consultar();
        if (!esGeneral)
        {
            if (string.IsNullOrWhiteSpace(categoriaArea)) query = query.Where(x => false);
            else query = query.Where(x => x.Categoria == categoriaArea);
        }
        query = AplicarFiltros(query, busqueda, estado, categoria, prioridad);

        // Filtro por día (fecha local de El Salvador convertida a rango UTC).
        if (fecha.HasValue)
        {
            var inicioUtc = fecha.Value.Date.UtcDesdeHoraElSalvador();
            var finUtc = inicioUtc.AddDays(1);
            query = query.Where(x => x.FechaCreacion >= inicioUtc && x.FechaCreacion < finUtc);
        }

        return await ConstruirListaAsync(query, busqueda, estado, categoria, prioridad, fecha, pagina, tamano);
    }

    private async Task<ListaDenunciasViewModel> ConstruirListaAsync(
        IQueryable<Denuncia> query,
        string? busqueda,
        string? estado,
        string? categoria,
        string? prioridad,
        DateTime? fecha,
        int pagina,
        int tamano)
    {
        pagina = Math.Max(pagina, 1);
        tamano = Math.Clamp(tamano, 1, 50);
        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.FechaCreacion)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToListAsync();

        return new ListaDenunciasViewModel
        {
            Denuncias = items,
            Paginacion = new PaginacionViewModel(pagina, tamano, total),
            Busqueda = busqueda,
            Estado = estado,
            Categoria = categoria,
            Prioridad = prioridad,
            Fecha = fecha
        };
    }

    private static IQueryable<Denuncia> AplicarFiltros(
        IQueryable<Denuncia> query,
        string? busqueda,
        string? estado,
        string? categoria,
        string? prioridad)
    {
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var texto = busqueda.Trim();
            query = query.Where(x =>
                x.Ticket.Contains(texto) ||
                x.Direccion.Contains(texto) ||
                x.Descripcion.Contains(texto));
        }
        if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(x => x.Estado == estado);
        if (!string.IsNullOrWhiteSpace(categoria)) query = query.Where(x => x.Categoria == categoria);
        if (!string.IsNullOrWhiteSpace(prioridad)) query = query.Where(x => x.Prioridad == prioridad);
        return query;
    }

    public Task<Denuncia?> ObtenerPorIdAsync(
        int id,
        int? ciudadanoId,
        int? administradorId,
        bool esGeneral,
        string? categoriaArea)
    {
        var query = AplicarAutorizacion(_denuncias.Consultar(), ciudadanoId, administradorId, esGeneral, categoriaArea);
        return query.FirstOrDefaultAsync(x => x.Id == id);
    }

    public Task<Denuncia?> ObtenerPorTicketAsync(
        string ticket,
        int? ciudadanoId,
        int? administradorId,
        bool esGeneral,
        string? categoriaArea)
    {
        var query = AplicarAutorizacion(_denuncias.Consultar(), ciudadanoId, administradorId, esGeneral, categoriaArea);
        return query.FirstOrDefaultAsync(x => x.Ticket == ticket);
    }

    private static IQueryable<Denuncia> AplicarAutorizacion(
        IQueryable<Denuncia> query,
        int? ciudadanoId,
        int? administradorId,
        bool esGeneral,
        string? categoriaArea)
    {
        if (ciudadanoId.HasValue) return query.Where(x => x.CiudadanoId == ciudadanoId.Value);
        if (administradorId.HasValue)
        {
            if (esGeneral) return query;
            return string.IsNullOrWhiteSpace(categoriaArea)
                ? query.Where(x => false)
                : query.Where(x => x.Categoria == categoriaArea);
        }
        return query.Where(x => false);
    }

    public async Task<bool> CambiarEstadoAsync(
        int id,
        CambiarEstadoDenunciaViewModel vm,
        int administradorId,
        bool esGeneral,
        string? categoriaArea)
    {
        var denuncia = await ObtenerPorIdAsync(id, null, administradorId, esGeneral, categoriaArea);
        if (denuncia == null || !EstadosDenuncia.Todos.Contains(vm.Estado)) return false;
        if (vm.Estado == EstadosDenuncia.Finalizado && string.IsNullOrWhiteSpace(vm.Resultado)) return false;

        var anterior = denuncia.Estado;
        denuncia.Estado = vm.Estado;
        denuncia.Prioridad = vm.Prioridad != null && PrioridadesDenuncia.Todas.Contains(vm.Prioridad)
            ? vm.Prioridad
            : denuncia.Prioridad;
        denuncia.Departamento = string.IsNullOrWhiteSpace(vm.Departamento) ? null : vm.Departamento.Trim();
        denuncia.Resultado = string.IsNullOrWhiteSpace(vm.Resultado) ? null : vm.Resultado.Trim();
        denuncia.FechaActualizacion = DateTime.UtcNow;

        if (anterior != vm.Estado)
        {
            _db.HistorialEstados.Add(new HistorialEstado
            {
                DenunciaId = denuncia.Id,
                AdministradorId = administradorId,
                EstadoAnterior = anterior,
                EstadoNuevo = vm.Estado,
                Mensaje = $"Estado cambiado de {anterior} a {vm.Estado}.",
                FechaCambio = DateTime.UtcNow
            });

            if (denuncia.CiudadanoId.HasValue)
            {
                _db.Notificaciones.Add(new Notificacion
                {
                    CiudadanoId = denuncia.CiudadanoId.Value,
                    DenunciaId = denuncia.Id,
                    Tipo = TiposNotificacion.EstadoCambiado,
                    Titulo = "Tu denuncia cambió de estado",
                    Mensaje = $"Tu denuncia {denuncia.Ticket} pasó de {anterior} a {vm.Estado}.",
                    Fecha = DateTime.UtcNow
                });
            }
        }
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DerivarAsync(
        int id,
        string departamento,
        int administradorId,
        bool esGeneral,
        string? categoriaArea)
    {
        if (string.IsNullOrWhiteSpace(departamento)) return false;
        var denuncia = await ObtenerPorIdAsync(id, null, administradorId, esGeneral, categoriaArea);
        if (denuncia == null) return false;
        if (denuncia.Estado is EstadosDenuncia.Negada or EstadosDenuncia.Duplicada) return false;

        var destino = departamento.Trim();
        var anterior = denuncia.Estado;
        denuncia.Departamento = destino;
        if (denuncia.Estado != EstadosDenuncia.Finalizado)
            denuncia.Estado = EstadosDenuncia.EnviadoAlcaldia;
        denuncia.FechaActualizacion = DateTime.UtcNow;

        _db.HistorialEstados.Add(new HistorialEstado
        {
            DenunciaId = denuncia.Id,
            AdministradorId = administradorId,
            EstadoAnterior = anterior,
            EstadoNuevo = denuncia.Estado,
            Mensaje = $"Denuncia derivada al departamento {destino}.",
            FechaCambio = DateTime.UtcNow
        });

        if (denuncia.CiudadanoId.HasValue)
        {
            _db.Notificaciones.Add(new Notificacion
            {
                CiudadanoId = denuncia.CiudadanoId.Value,
                DenunciaId = denuncia.Id,
                Tipo = TiposNotificacion.EstadoCambiado,
                Titulo = "Tu denuncia fue derivada",
                Mensaje = $"Tu denuncia {denuncia.Ticket} fue enviada a {destino} para su atención.",
                Fecha = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> MarcarDuplicadoAsync(
        int duplicadaId,
        int originalId,
        int administradorId,
        bool esGeneral,
        string? categoriaArea)
    {
        if (duplicadaId == originalId) return false;
        var duplicada = await ObtenerPorIdAsync(duplicadaId, null, administradorId, esGeneral, categoriaArea);
        var original = await ObtenerPorIdAsync(originalId, null, administradorId, esGeneral, categoriaArea);
        if (duplicada == null || original == null) return false;
        if (duplicada.Categoria != original.Categoria) return false;

        duplicada.EsDuplicado = true;
        duplicada.DenunciaOriginalId = original.Id;
        duplicada.FechaActualizacion = DateTime.UtcNow;
        _db.HistorialEstados.Add(new HistorialEstado
        {
            DenunciaId = duplicada.Id,
            AdministradorId = administradorId,
            EstadoAnterior = duplicada.Estado,
            EstadoNuevo = duplicada.Estado,
            Mensaje = $"Marcada como duplicado de {original.Ticket}.",
            FechaCambio = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<EstadisticasDenunciasViewModel> EstadisticasAsync(bool esGeneral, string? categoriaArea)
    {
        var query = _denuncias.Consultar();
        if (!esGeneral)
            query = string.IsNullOrWhiteSpace(categoriaArea)
                ? query.Where(x => false)
                : query.Where(x => x.Categoria == categoriaArea);

        var total = await query.CountAsync();
        return new EstadisticasDenunciasViewModel
        {
            Total = total,
            SuperUrgentes = await query.CountAsync(x => x.Prioridad == PrioridadesDenuncia.SuperUrgente),
            EnProceso = await query.CountAsync(x => x.Estado == EstadosDenuncia.EnProceso),
            Finalizadas = await query.CountAsync(x => x.Estado == EstadosDenuncia.Finalizado),
            Enviadas = await query.CountAsync(x => x.Estado == EstadosDenuncia.EnviadoAlcaldia)
        };
    }

    public async Task<ReportesViewModel> ReportesAsync(bool esGeneral, string? categoriaArea)
    {
        var query = _denuncias.Consultar().AsNoTracking();
        if (!esGeneral)
            query = string.IsNullOrWhiteSpace(categoriaArea)
                ? query.Where(x => false)
                : query.Where(x => x.Categoria == categoriaArea);

        var stats = await EstadisticasAsync(esGeneral, categoriaArea);
        var ahora = DateTime.UtcNow;

        // Denuncias por tipo de incidente (categorías reales con conteo > 0).
        var porTipo = await query
            .GroupBy(x => x.Categoria)
            .Select(g => new { Categoria = g.Key, Total = g.Count() })
            .OrderByDescending(x => x.Total)
            .ToListAsync();

        // Distribución por estado.
        var porEstado = await query
            .GroupBy(x => x.Estado)
            .Select(g => new { Estado = g.Key, Total = g.Count() })
            .ToListAsync();
        var totalEstados = porEstado.Sum(x => x.Total);
        var estados = EstadosDenuncia.Todos
            .Select(e =>
            {
                var cantidad = porEstado.FirstOrDefault(x => x.Estado == e)?.Total ?? 0;
                return new ConteoEstadoReporte
                {
                    Estado = e,
                    Cantidad = cantidad,
                    Porcentaje = totalEstados == 0 ? 0 : (int)Math.Round(cantidad * 100.0 / totalEstados)
                };
            })
            .ToList();

        // Series temporales (últimos 7 días, últimas 6 semanas, últimos 12 meses).
        var desde = ahora.AddDays(-7);
        var recientes = (await query
                .Where(x => x.FechaCreacion >= desde)
                .Select(x => new { x.FechaCreacion, x.Estado, x.FechaActualizacion })
                .ToListAsync())
            .Select(x => (x.FechaCreacion, x.Estado, x.FechaActualizacion))
            .ToList();

        var semana = ConstruirSemana(recientes);
        var mes = await ConstruirMesAsync(query, ahora);
        var anio = await ConstruirAnioAsync(query, ahora);

        return new ReportesViewModel
        {
            Estadisticas = stats,
            TiposEtiquetas = porTipo.Select(x => x.Categoria).ToList(),
            TiposValores = porTipo.Select(x => x.Total).ToList(),
            Estados = estados,
            Semana = semana,
            Mes = mes,
            Anio = anio
        };
    }

    private static ReportePeriodo ConstruirSemana(
        IReadOnlyList<(DateTime FechaCreacion, string Estado, DateTime? FechaActualizacion)> datos)
    {
        var etiquetas = new List<string>();
        var recibidas = new List<int>();
        var finalizadas = new List<int>();
        var hoy = DateTime.UtcNow.Date;
        for (var i = 6; i >= 0; i--)
        {
            var dia = hoy.AddDays(-i);
            etiquetas.Add(dia.ToString("ddd", new System.Globalization.CultureInfo("es-SV")));
            recibidas.Add(datos.Count(x => x.FechaCreacion.Date == dia));
            finalizadas.Add(datos.Count(x =>
                x.Estado == EstadosDenuncia.Finalizado &&
                (x.FechaActualizacion ?? x.FechaCreacion).Date == dia));
        }
        return new ReportePeriodo
        {
            Etiquetas = etiquetas,
            Recibidas = recibidas,
            Finalizadas = finalizadas
        };
    }

    private async Task<ReportePeriodo> ConstruirMesAsync(IQueryable<Denuncia> query, DateTime ahora)
    {
        // Últimas 6 semanas: se agrupan en memoria para compatibilidad con SQL Server.
        var desde = ahora.AddDays(-42);
        var datos = await query
            .Where(x => x.FechaCreacion >= desde)
            .Select(x => new { x.FechaCreacion, x.Estado, x.FechaActualizacion })
            .ToListAsync();

        var etiquetas = new List<string>();
        var recibidas = new List<int>();
        var finalizadas = new List<int>();
        var inicioSemana = ahora.Date.AddDays(-((int)ahora.DayOfWeek == 0 ? 6 : (int)ahora.DayOfWeek - 1));
        for (var i = 5; i >= 0; i--)
        {
            var inicio = inicioSemana.AddDays(-7 * i);
            var fin = inicio.AddDays(7);
            etiquetas.Add(inicio.ToString("dd/MM"));
            recibidas.Add(datos.Count(x => x.FechaCreacion >= inicio && x.FechaCreacion < fin));
            finalizadas.Add(datos.Count(x =>
                x.Estado == EstadosDenuncia.Finalizado &&
                (x.FechaActualizacion ?? x.FechaCreacion) >= inicio &&
                (x.FechaActualizacion ?? x.FechaCreacion) < fin));
        }
        return new ReportePeriodo
        {
            Etiquetas = etiquetas,
            Recibidas = recibidas,
            Finalizadas = finalizadas
        };
    }

    private async Task<ReportePeriodo> ConstruirAnioAsync(IQueryable<Denuncia> query, DateTime ahora)
    {
        var desde = new DateTime(ahora.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var datos = await query
            .Where(x => x.FechaCreacion >= desde)
            .Select(x => new { x.FechaCreacion, x.Estado, x.FechaActualizacion })
            .ToListAsync();

        var etiquetas = new List<string>();
        var recibidas = new List<int>();
        var finalizadas = new List<int>();
        var cultura = new System.Globalization.CultureInfo("es-SV");
        for (var mes = 1; mes <= 12; mes++)
        {
            etiquetas.Add(cultura.DateTimeFormat.GetAbbreviatedMonthName(mes));
            recibidas.Add(datos.Count(x => x.FechaCreacion.Month == mes));
            finalizadas.Add(datos.Count(x =>
                x.Estado == EstadosDenuncia.Finalizado &&
                (x.FechaActualizacion ?? x.FechaCreacion).Month == mes));
        }
        return new ReportePeriodo
        {
            Etiquetas = etiquetas,
            Recibidas = recibidas,
            Finalizadas = finalizadas
        };
    }

    public async Task<IReadOnlyList<Denuncia>> MapaAsync(bool esGeneral, string? categoriaArea)
    {
        var query = _denuncias.Consultar().Where(x => x.Latitud.HasValue && x.Longitud.HasValue);
        if (!esGeneral)
            query = string.IsNullOrWhiteSpace(categoriaArea)
                ? query.Where(x => false)
                : query.Where(x => x.Categoria == categoriaArea);
        return await query.OrderByDescending(x => x.FechaCreacion).Take(500).ToListAsync();
    }

    public async Task<IReadOnlyList<Denuncia>> DuplicadosPendientesAsync(bool esGeneral, string? categoriaArea)
    {
        var query = _denuncias.Consultar().Where(x => !x.EsDuplicado);
        if (!esGeneral)
            query = string.IsNullOrWhiteSpace(categoriaArea)
                ? query.Where(x => false)
                : query.Where(x => x.Categoria == categoriaArea);
        return await query.OrderByDescending(x => x.FechaCreacion).Take(100).ToListAsync();
    }

    public async Task<Denuncia?> ActualizarAsync(
        int id,
        string descripcion,
        string direccion,
        string? referencia,
        decimal? latitud,
        decimal? longitud,
        bool coordenadaAproximada,
        int? ciudadanoId,
        int? administradorId,
        bool esGeneral,
        string? categoriaArea,
        CancellationToken ct = default)
    {
        var denuncia = await ObtenerPorIdAsync(
            id, ciudadanoId, administradorId, esGeneral, categoriaArea);
        if (denuncia == null) return null;

        // Un ciudadano solo puede editar mientras la denuncia este en su estado inicial.
        if (ciudadanoId.HasValue && denuncia.Estado != EstadosDenuncia.Recibido)
            throw new ConflictException(
                "Solo puedes editar la denuncia mientras este en estado inicial (Recibido).");

        var textoDescripcion = (descripcion ?? "").Trim();
        var textoDireccion = (direccion ?? "").Trim();
        if (textoDescripcion.Length is < 1 or > 500)
            throw new ValidationException("Descripcion invalida.");
        if (textoDireccion.Length is < 1 or > 180)
            throw new ValidationException("Direccion invalida.");

        denuncia.Descripcion = textoDescripcion;
        denuncia.Direccion = textoDireccion;
        denuncia.Referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        denuncia.Latitud = latitud;
        denuncia.Longitud = longitud;
        denuncia.CoordenadaAproximada = coordenadaAproximada;
        denuncia.FechaActualizacion = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return denuncia;
    }

    public async Task<bool> EliminarAsync(
        int id, int administradorId, bool esGeneral, string? categoriaArea,
        CancellationToken ct = default)
    {
        var denuncia = await ObtenerPorIdAsync(id, null, administradorId, esGeneral, categoriaArea);
        if (denuncia == null) return false;

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // Las relaciones Pendiente/cascade estan configuradas con NoAction: hay que limpiar
        // las referencias antes de borrar la denuncia para no violar las llaves foraneas.
        var pares = await _db.ParesDuplicados
            .Where(x => x.DenunciaAId == id || x.DenunciaBId == id)
            .ToListAsync(ct);
        if (pares.Count > 0) _db.ParesDuplicados.RemoveRange(pares);

        var referencias = await _db.Denuncias
            .Where(x => x.DenunciaOriginalId == id || x.DenunciaPrincipalId == id)
            .ToListAsync(ct);
        foreach (var referencia in referencias)
        {
            if (referencia.DenunciaOriginalId == id) referencia.DenunciaOriginalId = null;
            if (referencia.DenunciaPrincipalId == id) referencia.DenunciaPrincipalId = null;
        }

        _db.Denuncias.Remove(denuncia);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
