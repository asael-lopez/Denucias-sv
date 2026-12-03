using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SistemasDenuncias.Models;
using SistemasDenuncias.Services;

namespace SistemasDenuncias.ViewComponents;

public class DuplicadosPendientesViewComponent : ViewComponent
{
    private readonly IDuplicadoService _duplicados;

    public DuplicadosPendientesViewComponent(IDuplicadoService duplicados)
    {
        _duplicados = duplicados;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var user = HttpContext.User;
        var esGeneral = user.IsInRole(Roles.AdminGeneral);
        var categoria = user.FindFirstValue("categoria");
        var total = await _duplicados.ContarPendientesAsync(esGeneral, categoria);
        return View(total);
    }
}
