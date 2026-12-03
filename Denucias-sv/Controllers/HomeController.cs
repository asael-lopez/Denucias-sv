using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Controllers;

public class HomeController : Controller
{
    [AllowAnonymous]
    [HttpGet("/")]
    public IActionResult Index()
    {
        if (User.IsInRole(Roles.Ciudadano)) return Redirect("/home");
        if (User.IsInRole(Roles.AdminGeneral) || User.IsInRole(Roles.AdminArea)) return Redirect("/admin-dashboard");
        return Redirect("/login");
    }

    [AllowAnonymous]
    [HttpGet("/Home/Error")]
    public IActionResult Error(string? correlationId)
    {
        ViewBag.CorrelationId = correlationId;
        return View("/Views/Shared/Error.cshtml");
    }

    [AllowAnonymous]
    [HttpGet("/EstadoHttp/{statusCode}")]
    public IActionResult EstadoHttp(int statusCode)
    {
        Response.StatusCode = statusCode;
        ViewData["StatusCode"] = statusCode;
        return statusCode == 404
            ? View("/Views/Shared/NoEncontrado.cshtml")
            : statusCode == 403
                ? View("/Views/Shared/AccesoDenegado.cshtml")
                : View("/Views/Shared/Error.cshtml");
    }
}
