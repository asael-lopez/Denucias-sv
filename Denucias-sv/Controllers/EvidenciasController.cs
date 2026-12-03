using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Authorization;
using SistemasDenuncias.Data;
using SistemasDenuncias.Helpers;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Controllers;

[Authorize]
[Route("evidencias")]
public sealed class EvidenciasController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _environment;
    private readonly IAuthorizationService _authorization;

    public EvidenciasController(
        ApplicationDbContext db,
        IWebHostEnvironment environment,
        IAuthorizationService authorization)
    {
        _db = db;
        _environment = environment;
        _authorization = authorization;
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Ver(int id)
    {
        var evidencia = await _db.Evidencias
            .AsNoTracking()
            .Include(x => x.Denuncia)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (evidencia == null || !await PuedeVerAsync(evidencia.Denuncia))
            return NotFound();

        if (string.IsNullOrWhiteSpace(_environment.WebRootPath))
            return NotFound();

        var raiz = Path.GetFullPath(_environment.WebRootPath);
        var rutaRelativa = evidencia.RutaArchivo
            .TrimStart('/', '\\')
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
        var rutaCompleta = Path.GetFullPath(Path.Combine(raiz, rutaRelativa));
        var prefijoRaiz = raiz.EndsWith(Path.DirectorySeparatorChar)
            ? raiz
            : raiz + Path.DirectorySeparatorChar;
        if (!rutaCompleta.StartsWith(prefijoRaiz, StringComparison.OrdinalIgnoreCase) ||
            !System.IO.File.Exists(rutaCompleta))
            return NotFound();

        return PhysicalFile(rutaCompleta, evidencia.ContentType);
    }

    private async Task<bool> PuedeVerAsync(Denuncia denuncia)
    {
        if (User.IsInRole(Roles.Ciudadano))
            return User.UsuarioId() == denuncia.CiudadanoId;

        if (User.IsInRole(Roles.AdminGeneral))
            return true;

        if (!User.IsInRole(Roles.AdminArea))
            return false;

        var resultado = await _authorization.AuthorizeAsync(
            User,
            new CategoriaResource(denuncia.Categoria),
            Politicas.PuedeGestionarCategoria);
        return resultado.Succeeded;
    }
}
