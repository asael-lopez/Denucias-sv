using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Data;
using SistemasDenuncias.Helpers;

namespace SistemasDenuncias.ViewComponents;

public class NotificacionesPendientesViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _db;

    public NotificacionesPendientesViewComponent(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var ciudadanoId = HttpContext.User.UsuarioId();
        var total = ciudadanoId.HasValue
            ? await _db.Notificaciones.CountAsync(x =>
                x.CiudadanoId == ciudadanoId.Value && !x.Leida)
            : 0;
        return View(total);
    }
}
