using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemasDenuncias.Data;
using SistemasDenuncias.Helpers;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;
using SistemasDenuncias.Services;
using SistemasDenuncias.ViewModels;
using SistemasDenuncias.Authorization;
using SistemasDenuncias.Exceptions;

namespace SistemasDenuncias.Controllers;

/// <summary>Páginas del ciudadano. Todas protegidas: solo el rol Ciudadano.</summary>
[Authorize(Policy = Politicas.SoloCiudadano)]
public class CiudadanoController : Controller
{
    private readonly ICiudadanoRepository _ciudadanos;
    private readonly IAuthService _auth;
    private readonly IDenunciaService _denuncias;
    private readonly IAuditoriaService _auditoria;
    private readonly ICookieSignInService _cookieSignIn;
    private readonly ApplicationDbContext _db;

    public CiudadanoController(
        ICiudadanoRepository ciudadanos,
        IAuthService auth,
        IDenunciaService denuncias,
        IAuditoriaService auditoria,
        ICookieSignInService cookieSignIn,
        ApplicationDbContext db)
    {
        _ciudadanos = ciudadanos;
        _auth = auth;
        _denuncias = denuncias;
        _auditoria = auditoria;
        _cookieSignIn = cookieSignIn;
        _db = db;
    }

    [HttpGet("home")]
    public async Task<IActionResult> Home(string? ticket)
    {
        var ciudadanoId = User.UsuarioId();
        if (!ciudadanoId.HasValue) return Redirect("/login");

        var vm = await _denuncias.HomeCiudadanoAsync(ciudadanoId.Value, ticket);
        if (Request.Query.ContainsKey("ticket") && string.IsNullOrWhiteSpace(ticket))
        {
            vm.BusquedaTicket = "";
            vm.ErrorTicket = "Ingresa un número de ticket para consultar tu denuncia.";
        }
        if (!string.IsNullOrEmpty(vm.TicketEncontrado))
            return Redirect($"/estado/{Uri.EscapeDataString(vm.TicketEncontrado)}");
        return View(vm);
    }
    [HttpGet("crear-denuncia")]
    public IActionResult CrearDenuncia() => View(new CrearDenunciaViewModel());

    [HttpPost("crear-denuncia")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> CrearDenuncia(CrearDenunciaViewModel vm, IFormFile? foto)
    {
        if (!ModelState.IsValid)
            return EsAjax() ? ValidationProblem(ModelState) : View(vm);
        try
        {
            var denuncia = await _denuncias.CrearCiudadanoAsync(User.UsuarioId()!.Value, vm, foto);
            if (denuncia == null) return NotFound();
            return Redirect($"/ticket/{Uri.EscapeDataString(denuncia.Ticket)}");
        }
        catch (AplicacionException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return EsAjax() ? ValidationProblem(ModelState) : View(vm);
        }
    }

    private bool EsAjax() =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    [HttpGet("mis-denuncias")]
    public async Task<IActionResult> MisDenuncias(
        string? busqueda,
        string? estado,
        string? categoria,
        int pagina = 1,
        int tamano = 10)
    {
        var ciudadanoId = User.UsuarioId();
        if (!ciudadanoId.HasValue)
            return Redirect("/login");

        var vm = await _denuncias.ListarCiudadanoAsync(
            ciudadanoId.Value, busqueda, estado, categoria, pagina, tamano);
        return View(vm);
    }

    [HttpGet("estado/{ticket}")]
    [HttpGet("estado")]
    public async Task<IActionResult> Estado(string? ticket)
    {
        ticket = ticket ?? Request.Query["ticket"].ToString();
        if (string.IsNullOrWhiteSpace(ticket)) return NotFound();
        var ciudadanoId = User.UsuarioId();
        if (!ciudadanoId.HasValue) return Redirect("/login");
        var denuncia = await _denuncias.ObtenerPorTicketAsync(
            ticket, ciudadanoId.Value, null, false, null);
        return denuncia == null ? NotFound() : View(denuncia);
    }

    [HttpGet("notificaciones")]
    public async Task<IActionResult> Notificaciones(int pagina = 1)
    {
        var ciudadanoIdValue = User.UsuarioId();
        if (!ciudadanoIdValue.HasValue) return Redirect("/login");
        var ciudadanoId = ciudadanoIdValue.Value;
        pagina = Math.Max(pagina, 1);
        const int tamano = 10;
        var query = _db.Notificaciones
            .AsNoTracking()
            .Where(x => x.CiudadanoId == ciudadanoId);
        var total = await query.CountAsync();
        var elementos = await query
            .OrderByDescending(x => x.Fecha)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToListAsync();

        return View(new NotificacionesViewModel
        {
            Elementos = elementos,
            Paginacion = new PaginacionViewModel(pagina, tamano, total)
        });
    }

    [HttpGet("notificaciones/{id:int}/abrir")]
    public async Task<IActionResult> AbrirNotificacion(int id)
    {
        var ciudadanoIdValue = User.UsuarioId();
        if (!ciudadanoIdValue.HasValue) return Redirect("/login");
        var ciudadanoId = ciudadanoIdValue.Value;
        var notificacion = await _db.Notificaciones
            .FirstOrDefaultAsync(x => x.Id == id && x.CiudadanoId == ciudadanoId);
        if (notificacion == null) return NotFound();

        notificacion.Leida = true;
        await _db.SaveChangesAsync();

        if (notificacion.DenunciaId.HasValue)
        {
            var denuncia = await _denuncias.ObtenerPorIdAsync(
                notificacion.DenunciaId.Value, ciudadanoId, null, false, null);
            if (denuncia != null)
                return Redirect($"/estado/{Uri.EscapeDataString(denuncia.Ticket)}");
        }
        return RedirectToAction(nameof(Notificaciones));
    }

    [HttpPost("notificaciones/leidas")]
    public async Task<IActionResult> MarcarTodasLeidas()
    {
        var ciudadanoIdValue = User.UsuarioId();
        if (!ciudadanoIdValue.HasValue) return Redirect("/login");
        var ciudadanoId = ciudadanoIdValue.Value;
        var pendientes = await _db.Notificaciones
            .Where(x => x.CiudadanoId == ciudadanoId && !x.Leida)
            .ToListAsync();
        foreach (var notificacion in pendientes) notificacion.Leida = true;
        await _db.SaveChangesAsync();
        TempData["Exito"] = "Todas las notificaciones fueron marcadas como leídas.";
        return RedirectToAction(nameof(Notificaciones));
    }

    [HttpGet("ticket/{ticket}")]
    [HttpGet("ticket")]
    public async Task<IActionResult> Ticket(string? ticket)
    {
        ticket = ticket ?? Request.Query["ticket"].ToString();
        if (string.IsNullOrWhiteSpace(ticket)) return NotFound();
        var ciudadanoId = User.UsuarioId();
        if (!ciudadanoId.HasValue) return Redirect("/login");
        var denuncia = await _denuncias.ObtenerPorTicketAsync(
            ticket, ciudadanoId.Value, null, false, null);
        return denuncia == null ? NotFound() : View(denuncia);
    }

    [HttpGet("ticket/{ticket}/pdf")]
    public async Task<IActionResult> DescargarTicketPdf(string ticket)
    {
        var denuncia = await _denuncias.ObtenerPorTicketAsync(
            ticket, User.UsuarioId(), null, false, null);
        if (denuncia == null) return NotFound();

        return File(PdfDenuncia.Generar(denuncia), "application/pdf", $"{denuncia.Ticket}.pdf");
    }

    // ------------------------------------------------------------ Mi cuenta
    [HttpGet("mi-cuenta")]
    public async Task<IActionResult> MiCuenta()
    {
        var vm = await ConstruirMiCuentaAsync();
        if (vm == null) return await CerrarYSalirAsync();
        vm.Exito = TempData["Exito"] as string;
        vm.Error = TempData["Error"] as string;
        vm.Seccion = TempData["Seccion"] as string ?? "datos";
        return View(vm);
    }

    [HttpPost("mi-cuenta/perfil")]
    public async Task<IActionResult> ActualizarPerfil(string? nombreCompleto, string? correo, string? seccion)
    {
        var res = await _auth.ActualizarPerfilAsync(User.UsuarioId()!.Value, nombreCompleto ?? "", correo ?? "");
        TempData["Seccion"] = seccion == "contacto" ? "contacto" : "datos";
        if (res.Exito)
        {
            TempData["Exito"] = "Datos actualizados.";
            // El nombre vive en la cookie: se vuelve a emitir para que el menú lo refleje.
            var c = await _ciudadanos.ObtenerPorIdAsync(User.UsuarioId()!.Value);
            if (c != null) await RefrescarCookieAsync(c.Id, c.NombreCompleto, c.Dui, c.PasswordVersion);
        }
        else TempData["Error"] = res.Error;
        return RedirectToAction(nameof(MiCuenta));
    }

    [HttpPost("mi-cuenta/password")]
    public async Task<IActionResult> CambiarPassword(string? actual, string? nueva, string? confirmar)
    {
        TempData["Seccion"] = "seguridad";
        if (nueva != confirmar) TempData["Error"] = "Las contraseñas nuevas no coinciden.";
        else
        {
            var res = await _auth.CambiarPasswordAsync(User.UsuarioId()!.Value, actual ?? "", nueva ?? "");
            if (res.Exito)
            {
                TempData["Exito"] = "Contraseña actualizada.";
                await _auditoria.RegistrarAsync(
                    "cambio_password",
                    "Ciudadano",
                    User.UsuarioId()?.ToString(),
                    User.UsuarioId(),
                    Roles.Ciudadano,
                    IpCliente());
                var ciudadano = await _ciudadanos.ObtenerPorIdAsync(User.UsuarioId()!.Value);
                if (ciudadano != null)
                    await RefrescarCookieAsync(
                        ciudadano.Id,
                        ciudadano.NombreCompleto,
                        ciudadano.Dui,
                        ciudadano.PasswordVersion);
            }
            else TempData["Error"] = res.Error;
        }
        return RedirectToAction(nameof(MiCuenta));
    }

    // ------------------------------------------------------------ Helpers
    private async Task<MiCuentaViewModel?> ConstruirMiCuentaAsync()
    {
        var c = await _ciudadanos.ObtenerPorIdAsync(User.UsuarioId() ?? 0);
        if (c == null) return null;
        return new MiCuentaViewModel
        {
            NombreCompleto = c.NombreCompleto,
            Dui = c.Dui,
            Correo = c.Correo,
            FechaCreacion = c.FechaCreacion
        };
    }

    private async Task<IActionResult> CerrarYSalirAsync()
    {
        await HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        return Redirect("/login");
    }

    private async Task RefrescarCookieAsync(int id, string nombre, string dui, int passwordVersion)
    {
        await _cookieSignIn.FirmarCiudadanoAsync(HttpContext, new Ciudadano
        {
            Id = id,
            NombreCompleto = nombre,
            Dui = dui,
            PasswordVersion = passwordVersion
        });
    }

    private string IpCliente() =>
        HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
}
