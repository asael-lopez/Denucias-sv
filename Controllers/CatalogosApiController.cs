using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemasDenuncias.Services;
using SistemasDenuncias.ViewModels;

namespace SistemasDenuncias.Controllers;

[ApiController]
[Route("api/catalogos")]
public class CatalogosApiController : ControllerBase
{
    private readonly ICatalogoService _catalogos;

    public CatalogosApiController(ICatalogoService catalogos)
    {
        _catalogos = catalogos;
    }

    [HttpGet("opciones")]
    [AllowAnonymous]
    [ProducesResponseType<OpcionesFormulariosViewModel>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OpcionesFormulariosViewModel>> ObtenerOpciones(CancellationToken cancellationToken)
    {
        var options = await _catalogos.ObtenerOpcionesParaFormulariosAsync();
        return Ok(options);
    }
}
