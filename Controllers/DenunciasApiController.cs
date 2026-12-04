using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;
using SistemasDenuncias.Services;
using SistemasDenuncias.ViewModels.Api;

namespace SistemasDenuncias.Controllers;

[ApiController]
[Route("api/denuncias")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roles.Ciudadano + "," + Roles.CualquierAdmin)]
[IgnoreAntiforgeryToken]
public class DenunciasApiController : ControllerBase
{
    private const long MaxEvidenceBytes = 10 * 1024 * 1024;
    private readonly IDenunciaService _denuncias;
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DenunciasApiController> _logger;

    public DenunciasApiController(
        IDenunciaService denuncias,
        ApplicationDbContext db,
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger<DenunciasApiController> logger)
    {
        _denuncias = denuncias;
        _db = db;
        _environment = environment;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DenunciaResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DenunciaResponse>>> Listar(CancellationToken cancellationToken)
    {
        var (ciudadanoId, categoriaAdmin) = FiltroUsuario();
        if (User.IsInRole(Roles.Ciudadano) && !ciudadanoId.HasValue)
            return Unauthorized();
        if (User.IsInRole(Roles.AdminArea) && string.IsNullOrWhiteSpace(categoriaAdmin))
            return Forbid();
        var items = await _denuncias.ListarAsync(ciudadanoId, categoriaAdmin, cancellationToken);
        return Ok(items.Select(Mapear));
    }

    [HttpGet("{id:int}", Name = "ApiDenunciaGetById")]
    [ProducesResponseType<DenunciaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DenunciaResponse>> Obtener(int id, CancellationToken cancellationToken)
    {
        var denuncia = await _denuncias.ObtenerAsync(id, cancellationToken);
        if (denuncia == null || !PuedeVer(denuncia)) return NotFound();
        return Ok(Mapear(denuncia));
    }

    [HttpGet("ticket/{ticket}")]
    [ProducesResponseType<DenunciaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DenunciaResponse>> ObtenerPorTicket(string ticket, CancellationToken cancellationToken)
    {
        var denuncia = await _denuncias.ObtenerPorTicketAsync(ticket.Trim(), cancellationToken);
        if (denuncia == null || !PuedeVer(denuncia)) return NotFound();
        return Ok(Mapear(denuncia));
    }

    [HttpPost]
    [ProducesResponseType<DenunciaResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DenunciaResponse>> Crear(
        [FromBody] CrearDenunciaRequest request,
        CancellationToken cancellationToken)
    {
        var isCitizen = User.IsInRole(Roles.Ciudadano);
        var userId = ObtenerUsuarioId();
        if (!userId.HasValue) return Unauthorized();
        var categoriaAdmin = User.IsInRole(Roles.AdminArea) ? User.FindFirstValue("categoria") : null;
        if (User.IsInRole(Roles.AdminArea) && string.IsNullOrWhiteSpace(categoriaAdmin))
            return Forbid();

        var result = await _denuncias.CrearAsync(
            request,
            isCitizen ? userId : null,
            isCitizen ? null : userId,
            User.FindFirstValue("name") ?? User.Identity?.Name ?? "Usuario",
            categoriaAdmin,
            cancellationToken);
        if (!result.Exito || result.Denuncia == null) return Problema(result);

        var response = Mapear(result.Denuncia);
        return CreatedAtRoute("ApiDenunciaGetById", new { id = result.Denuncia.Id }, response);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.CualquierAdmin)]
    [ProducesResponseType<DenunciaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DenunciaResponse>> Actualizar(
        int id,
        [FromBody] ActualizarDenunciaRequest request,
        CancellationToken cancellationToken)
    {
        var administratorId = ObtenerUsuarioId();
        if (!administratorId.HasValue) return Unauthorized();
        var result = await _denuncias.ActualizarAsync(
            id,
            request,
            administratorId.Value,
            User.FindFirstValue("name") ?? User.Identity?.Name ?? "Administrador",
            User.IsInRole(Roles.AdminArea) ? User.FindFirstValue("categoria") : null,
            cancellationToken);
        if (!result.Exito || result.Denuncia == null) return Problema(result);
        return Ok(Mapear(result.Denuncia));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.AdminGeneral)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Eliminar(int id, CancellationToken cancellationToken)
    {
        var administratorId = ObtenerUsuarioId();
        if (!administratorId.HasValue) return Unauthorized();
        var result = await _denuncias.EliminarAsync(
            id,
            administratorId.Value,
            User.FindFirstValue("name") ?? "Administrador",
            cancellationToken);
        return result.Exito ? NoContent() : Problema(result);
    }

    [HttpPost("{id:int}/duplicadas/{duplicadaId:int}")]
    [Authorize(Roles = Roles.AdminGeneral)]
    [ProducesResponseType<DenunciaResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DenunciaResponse>> MarcarDuplicada(
        int id,
        int duplicadaId,
        CancellationToken cancellationToken)
    {
        var administratorId = ObtenerUsuarioId();
        if (!administratorId.HasValue) return Unauthorized();
        var result = await _denuncias.MarcarDuplicadaAsync(id, duplicadaId, administratorId.Value, cancellationToken);
        if (!result.Exito || result.Denuncia == null) return Problema(result);
        return CreatedAtRoute("ApiDenunciaGetById", new { id }, Mapear(result.Denuncia));
    }

    [HttpPost("{id:int}/evidencias")]
    [Authorize(Roles = Roles.Ciudadano + "," + Roles.CualquierAdmin)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxEvidenceBytes + 65_536)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxEvidenceBytes + 65_536)]
    [ProducesResponseType<EvidenciaResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<EvidenciaResponse>> SubirEvidencia(
        int id,
        IFormFile? archivo,
        CancellationToken cancellationToken)
    {
        if (archivo == null || archivo.Length == 0)
            return ValidationProblem(new ValidationProblemDetails
            {
                Errors = new Dictionary<string, string[]> { ["archivo"] = ["Selecciona un archivo."] }
            });
        if (archivo.Length > MaxEvidenceBytes)
            return ValidationProblem(new ValidationProblemDetails
            {
                Errors = new Dictionary<string, string[]> { ["archivo"] = ["El archivo no puede superar 10 MB."] }
            });

        var denuncia = await _denuncias.ObtenerAsync(id, cancellationToken);
        if (denuncia == null || !PuedeVer(denuncia)) return NotFound();
        if (denuncia.Evidencias.Count >= 5)
            return Conflict(new ProblemDetails { Title = "La denuncia ya alcanzó el máximo de cinco evidencias." });

        var extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();
        var contentType = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => null
        };
        if (contentType == null)
            return ValidationProblem(new ValidationProblemDetails
            {
                Errors = new Dictionary<string, string[]> { ["archivo"] = ["Solo se permiten imágenes JPG o PNG válidas."] }
            });

        await using var memory = new MemoryStream();
        await archivo.CopyToAsync(memory, cancellationToken);
        var bytes = memory.ToArray();
        if (!EsImagenPermitida(bytes, extension))
            return ValidationProblem(new ValidationProblemDetails
            {
                Errors = new Dictionary<string, string[]> { ["archivo"] = ["El archivo no contiene datos válidos de JPG o PNG. Si la imagen es HEIC o WebP, conviértela a JPG o PNG y vuelve a adjuntarla."] }
            });

        var storedName = $"{Guid.NewGuid():N}{extension}";
        var directory = DirectorioEvidencias();
        Directory.CreateDirectory(directory);
        var fullPath = Path.GetFullPath(Path.Combine(directory, storedName));
        var originalName = Path.GetFileName(archivo.FileName);
        if (originalName.Length > 255) originalName = originalName[^255..];
        var evidence = new EvidenciaDenuncia
        {
            DenunciaId = id,
            NombreOriginal = originalName,
            NombreAlmacenado = storedName,
            ContentType = contentType,
            TamanoBytes = bytes.LongLength,
            HashSha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            Fecha = DateTime.UtcNow
        };

        var persisted = false;
        try
        {
            await System.IO.File.WriteAllBytesAsync(fullPath, bytes, cancellationToken);
            _db.EvidenciasDenuncia.Add(evidence);
            await _db.SaveChangesAsync(cancellationToken);
            persisted = true;
        }
        finally
        {
            if (!persisted && System.IO.File.Exists(fullPath))
            {
                try
                {
                    System.IO.File.Delete(fullPath);
                }
                catch (IOException cleanupException)
                {
                    _logger.LogError(cleanupException, "No se pudo limpiar el archivo temporal de evidencia {EvidenceFile}.", storedName);
                }
                catch (UnauthorizedAccessException cleanupException)
                {
                    _logger.LogError(cleanupException, "No se pudo limpiar el archivo temporal de evidencia {EvidenceFile}.", storedName);
                }
            }
        }

        var response = MapearEvidencia(evidence);
        return Created(response.Url, response);
    }

    [HttpGet("{id:int}/evidencias/{evidenciaId:int}")]
    public async Task<IActionResult> DescargarEvidencia(int id, int evidenciaId, CancellationToken cancellationToken)
    {
        var denuncia = await _denuncias.ObtenerAsync(id, cancellationToken);
        if (denuncia == null || !PuedeVer(denuncia)) return NotFound();
        var evidence = denuncia.Evidencias.FirstOrDefault(e => e.Id == evidenciaId);
        if (evidence == null) return NotFound();

        var directory = DirectorioEvidencias();
        var path = Path.GetFullPath(Path.Combine(directory, Path.GetFileName(evidence.NombreAlmacenado)));
        if (!path.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || !System.IO.File.Exists(path))
            return NotFound();

        return PhysicalFile(path, evidence.ContentType, evidence.NombreOriginal);
    }

    private (int? CiudadanoId, string? CategoriaAdmin) FiltroUsuario()
    {
        if (User.IsInRole(Roles.Ciudadano)) return (ObtenerUsuarioId(), null);
        return (null, User.IsInRole(Roles.AdminArea) ? User.FindFirstValue("categoria") : null);
    }

    private int? ObtenerUsuarioId() =>
        int.TryParse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : null;

    private bool PuedeVer(Denuncia denuncia)
    {
        if (User.IsInRole(Roles.AdminGeneral)) return true;
        if (User.IsInRole(Roles.AdminArea))
            return string.Equals(denuncia.Categoria?.Nombre, User.FindFirstValue("categoria"), StringComparison.OrdinalIgnoreCase);
        return User.IsInRole(Roles.Ciudadano) && denuncia.CiudadanoId == ObtenerUsuarioId();
    }

    private DenunciaResponse Mapear(Denuncia denuncia) => new()
    {
        Id = denuncia.Id,
        Ticket = denuncia.Ticket,
        CategoriaId = denuncia.CategoriaId,
        Tipo = denuncia.Categoria?.Nombre ?? "Sin categoría",
        EstadoId = denuncia.EstadoId,
        Estado = denuncia.Estado?.Nombre ?? "Sin estado",
        PrioridadId = denuncia.PrioridadId,
        Prioridad = denuncia.Prioridad?.Nombre ?? "Sin prioridad",
        DepartamentoId = denuncia.DepartamentoId,
        Departamento = denuncia.Departamento?.Nombre ?? string.Empty,
        Descripcion = denuncia.Descripcion,
        Direccion = denuncia.Direccion,
        Referencia = denuncia.Referencia,
        Latitud = denuncia.Latitud,
        Longitud = denuncia.Longitud,
        Resultado = denuncia.Resultado,
        FechaCreacion = denuncia.FechaCreacion,
        FechaActualizacion = denuncia.FechaActualizacion,
        DuiCiudadano = denuncia.Ciudadano?.Dui,
        NombreCiudadano = denuncia.Ciudadano?.NombreCompleto,
        Historial = denuncia.Historial.Select(h => new HistorialResponse
        {
            Tipo = h.Tipo,
            Estado = h.Estado?.Nombre,
            Detalle = h.Detalle,
            ActorNombre = h.ActorNombre,
            Fecha = h.Fecha
        }).ToList(),
        Evidencias = denuncia.Evidencias.Select(MapearEvidencia).ToList()
    };

    private EvidenciaResponse MapearEvidencia(EvidenciaDenuncia evidencia) => new()
    {
        Id = evidencia.Id,
        Nombre = evidencia.NombreOriginal,
        ContentType = evidencia.ContentType,
        TamanoBytes = evidencia.TamanoBytes,
        Url = $"/api/denuncias/{evidencia.DenunciaId}/evidencias/{evidencia.Id}"
    };

    private ObjectResult Problema(ResultadoDenuncia result) =>
        StatusCode(result.StatusCode, new ProblemDetails
        {
            Status = result.StatusCode,
            Title = result.Error ?? "La operación no pudo completarse."
        });

    private string DirectorioEvidencias()
    {
        var configuredDirectory = _configuration["EvidenceStorage:Directory"];
        var directory = string.IsNullOrWhiteSpace(configuredDirectory)
            ? Path.Combine(_environment.ContentRootPath, "App_Data", "uploads", "denuncias")
            : configuredDirectory;
        return Path.GetFullPath(directory);
    }

    private static bool EsImagenPermitida(byte[] bytes, string extension)
    {
        if (extension is ".jpg" or ".jpeg")
            return bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[^1] == 0xD9;
        return extension == ".png"
            && bytes.Length >= 8
            && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A;
    }
}
