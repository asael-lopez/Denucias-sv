using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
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

/// <summary>Páginas administrativas (admin-*). Solo AdminGeneral o AdminArea.</summary>
[Authorize(Policy = Politicas.SoloAdmins)]
public class AdminController : Controller
{
    private readonly IAdministradorRepository _admins;
    private readonly IAuthService _auth;
    private readonly IDenunciaService _denuncias;
    private readonly IAuditoriaService _auditoria;
    private readonly ApplicationDbContext _db;
    private readonly IAuthorizationService _authorization;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        IAdministradorRepository admins,
        IAuthService auth,
        IDenunciaService denuncias,
        IAuditoriaService auditoria,
        ApplicationDbContext db,
        IAuthorizationService authorization,
        UserManager<ApplicationUser> userManager,
        ILogger<AdminController> logger)
    {
        _admins = admins;
        _auth = auth;
        _denuncias = denuncias;
        _auditoria = auditoria;
        _db = db;
        _authorization = authorization;
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet("admin-dashboard")]
    public async Task<IActionResult> Dashboard(
        string? busqueda,
        string? estado,
        string? categoria,
        string? prioridad,
        DateTime? fecha,
        int pagina = 1,
        int tamano = 10)
    {
        var esGeneral = User.IsInRole(Roles.AdminGeneral);
        var categoriaArea = User.FindFirst("categoria")?.Value;
        var vm = new DashboardAdminViewModel
        {
            Estadisticas = await _denuncias.EstadisticasAsync(esGeneral, categoriaArea),
            Recientes = await _denuncias.ListarAdministradorAsync(
                User.UsuarioId(), esGeneral, categoriaArea,
                busqueda, estado, categoria, prioridad, fecha, pagina, tamano)
        };
        return View(vm);
    }

    [HttpGet("admin-denuncias")]
    public async Task<IActionResult> Denuncias(
        string? busqueda,
        string? estado,
        string? categoria,
        string? prioridad,
        DateTime? fecha,
        int pagina = 1,
        int tamano = 10)
    {
        var vm = await _denuncias.ListarAdministradorAsync(
            User.UsuarioId(),
            User.IsInRole(Roles.AdminGeneral),
            User.FindFirst("categoria")?.Value,
            busqueda, estado, categoria, prioridad, fecha, pagina, tamano);
        return View(vm);
    }

    [HttpGet("admin-detalle/{id:int}")]
    [HttpGet("admin-detalle")]
    public async Task<IActionResult> Detalle(int id)
    {
        if (id == 0 && int.TryParse(Request.Query["id"], out var queryId)) id = queryId;
        if (id == 0)
        {
            var ticket = Request.Query["ticket"].ToString();
            if (!string.IsNullOrWhiteSpace(ticket))
            {
                var porTicket = await _denuncias.ObtenerPorTicketAsync(
                    ticket, null, User.UsuarioId(), User.IsInRole(Roles.AdminGeneral),
                    User.FindFirst("categoria")?.Value);
                return porTicket == null ? NotFound() : View(porTicket);
            }
            return NotFound();
        }

        var denuncia = await _denuncias.ObtenerPorIdAsync(
            id, null, User.UsuarioId(), User.IsInRole(Roles.AdminGeneral),
            User.FindFirst("categoria")?.Value);
        if (denuncia == null) return NotFound();
        var autorizacion = await _authorization.AuthorizeAsync(
            User,
            new CategoriaResource(denuncia.Categoria),
            Politicas.PuedeGestionarCategoria);
        return autorizacion.Succeeded ? View(denuncia) : NotFound();
    }

    [HttpPost("admin-detalle/{id:int}")]
    public async Task<IActionResult> CambiarEstado(int id, CambiarEstadoDenunciaViewModel vm)
    {
        if (!ModelState.IsValid) return BadRequest();
        var ok = await _denuncias.CambiarEstadoAsync(
            id, vm, User.UsuarioId()!.Value, User.IsInRole(Roles.AdminGeneral),
            User.FindFirst("categoria")?.Value);
        if (!ok)
        {
            TempData["Error"] = vm.Estado == EstadosDenuncia.Finalizado &&
                                string.IsNullOrWhiteSpace(vm.Resultado)
                ? "Para finalizar la denuncia debes indicar el resultado de la atención."
                : "No se pudieron guardar los cambios.";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        await _auditoria.RegistrarAsync(
            "cambio_estado_denuncia",
            "Denuncia",
            id.ToString(),
            User.UsuarioId(),
            User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value,
            IpCliente());
        TempData["Exito"] = "Cambios guardados y visibles para el ciudadano.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost("admin-detalle/{id:int}/derivar")]
    public async Task<IActionResult> Derivar(int id, string? departamento)
    {
        if (string.IsNullOrWhiteSpace(departamento))
        {
            TempData["Error"] = "Selecciona el departamento de destino antes de derivar.";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        var ok = await _denuncias.DerivarAsync(
            id, departamento, User.UsuarioId()!.Value, User.IsInRole(Roles.AdminGeneral),
            User.FindFirst("categoria")?.Value);
        if (!ok)
        {
            TempData["Error"] = "No se pudo derivar la denuncia.";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        await _auditoria.RegistrarAsync(
            "derivar_denuncia",
            "Denuncia",
            id.ToString(),
            User.UsuarioId(),
            User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value,
            IpCliente());
        TempData["Exito"] = $"La denuncia fue derivada a {departamento.Trim()} y el ciudadano fue notificado.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost("admin-detalle/{id:int}/duplicados")]
    public async Task<IActionResult> EnviarADuplicados(
        int id,
        [FromServices] IDuplicadoService duplicados)
    {
        var esGeneral = User.IsInRole(Roles.AdminGeneral);
        var categoria = User.FindFirst("categoria")?.Value;
        var denuncia = await _denuncias.ObtenerPorIdAsync(
            id, null, User.UsuarioId(), esGeneral, categoria);
        if (denuncia == null) return NotFound();
        if (denuncia.Estado is EstadosDenuncia.Negada or
            EstadosDenuncia.Duplicada or
            EstadosDenuncia.Finalizado)
            return NotFound();

        var resultado = await duplicados.EnviarAZonaDuplicadosAsync(
            id, User.UsuarioId()!.Value);

        if (resultado.Estado == "Creado")
        {
            TempData["Exito"] = "La denuncia se envió a la zona de duplicados.";
            return Redirect($"/admin-duplicados?par={resultado.Par!.Id}");
        }
        if (resultado.Estado == "YaEnZona")
        {
            TempData["AvisoDuplicados"] = resultado.Par!.Id;
            TempData["Aviso"] = "La denuncia ya se encuentra en la zona de duplicados.";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        TempData["Aviso"] = "No se encontraron denuncias similares para comparar.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost("admin-detalle/{id:int}/negar")]
    public async Task<IActionResult> NegarDenuncia(
        int id,
        NegarDenunciaViewModel vm,
        [FromServices] IEmailSender email)
    {
        var esGeneral = User.IsInRole(Roles.AdminGeneral);
        var categoria = User.FindFirst("categoria")?.Value;
        var denuncia = await _denuncias.ObtenerPorIdAsync(
            id, null, User.UsuarioId(), esGeneral, categoria);
        if (denuncia == null) return NotFound();

        if (denuncia.Estado is EstadosDenuncia.Finalizado or
            EstadosDenuncia.Negada or
            EstadosDenuncia.Duplicada)
            return NotFound();

        if (!ModelState.IsValid)
        {
            ViewBag.NegarVm = vm;
            ViewBag.AbrirModalNegacion = true;
            return View("Detalle", denuncia);
        }

        var ahora = DateTime.UtcNow;
        await using var tx = await _db.Database.BeginTransactionAsync();

        var rastreador = await _db.Denuncias
            .Include(x => x.Ciudadano)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (rastreador == null) return NotFound();
        if (rastreador.Estado is EstadosDenuncia.Finalizado or
            EstadosDenuncia.Negada or
            EstadosDenuncia.Duplicada)
            return NotFound();

        var anterior = rastreador.Estado;
        rastreador.Estado = EstadosDenuncia.Negada;
        rastreador.MotivoNegacion = vm.Motivo.Trim();
        rastreador.NegadaPorAdminId = User.UsuarioId();
        rastreador.FechaNegacion = ahora;
        rastreador.FechaActualizacion = ahora;

        _db.HistorialEstados.Add(new HistorialEstado
        {
            DenunciaId = rastreador.Id,
            AdministradorId = User.UsuarioId(),
            EstadoAnterior = anterior,
            EstadoNuevo = EstadosDenuncia.Negada,
            Mensaje = $"Denuncia negada: {vm.Motivo.Trim()}",
            FechaCambio = ahora
        });

        var paresPendientes = await _db.ParesDuplicados
            .Include(x => x.DenunciaA)
            .Include(x => x.DenunciaB)
            .Where(x => x.Estado == EstadosParDuplicado.Pendiente &&
                        (x.DenunciaAId == id || x.DenunciaBId == id))
            .ToListAsync();

        foreach (var par in paresPendientes)
        {
            par.Estado = EstadosParDuplicado.Separadas;
            par.ResueltoPorAdminId = User.UsuarioId();
            par.FechaResolucion = ahora;

            var otraDenuncia = par.DenunciaAId == id ? par.DenunciaB : par.DenunciaA;
            _db.HistorialEstados.Add(new HistorialEstado
            {
                DenunciaId = otraDenuncia.Id,
                AdministradorId = User.UsuarioId(),
                EstadoAnterior = otraDenuncia.Estado,
                EstadoNuevo = otraDenuncia.Estado,
                Mensaje = "El posible duplicado fue anulado porque uno de los casos fue negado.",
                FechaCambio = ahora
            });
            if (otraDenuncia.CiudadanoId.HasValue)
            {
                _db.Notificaciones.Add(new Notificacion
                {
                    CiudadanoId = otraDenuncia.CiudadanoId.Value,
                    DenunciaId = otraDenuncia.Id,
                    Tipo = TiposNotificacion.EstadoCambiado,
                    Titulo = "Tu denuncia continuará como caso independiente",
                    Mensaje = $"El reporte {rastreador.Ticket}, comparado con tu denuncia {otraDenuncia.Ticket}, fue negado.",
                    Fecha = ahora
                });
            }
        }

        if (rastreador.CiudadanoId.HasValue)
        {
            _db.Notificaciones.Add(new Notificacion
            {
                CiudadanoId = rastreador.CiudadanoId.Value,
                DenunciaId = rastreador.Id,
                Tipo = TiposNotificacion.Negada,
                Titulo = "Tu denuncia fue negada",
                Mensaje = $"Tu denuncia {rastreador.Ticket} fue negada. Motivo: {vm.Motivo.Trim()}",
                Fecha = ahora
            });
        }

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _auditoria.RegistrarAsync(
            "negar_denuncia",
            "Denuncia",
            id.ToString(),
            User.UsuarioId(),
            User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value,
            IpCliente());

        if (rastreador.CiudadanoId.HasValue && rastreador.Ciudadano != null)
        {
            try
            {
                await email.EnviarAsync(
                    rastreador.Ciudadano.Correo,
                    "Tu denuncia fue negada",
                    $"Tu denuncia {rastreador.Ticket} fue negada. Motivo: {vm.Motivo.Trim()}");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "No se pudo enviar el correo de notificación para la denuncia {DenunciaId}.",
                    id);
            }
        }

        TempData["Exito"] = "La denuncia fue negada y se registró una notificación en el portal del ciudadano.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpGet("admin-detalle/{id:int}/pdf")]
    public async Task<IActionResult> DescargarDetallePdf(int id)
    {
        var denuncia = await _denuncias.ObtenerPorIdAsync(
            id, null, User.UsuarioId(), User.IsInRole(Roles.AdminGeneral),
            User.FindFirst("categoria")?.Value);
        if (denuncia == null) return NotFound();

        return File(PdfDenuncia.Generar(denuncia), "application/pdf", $"{denuncia.Ticket}.pdf");
    }

    [HttpGet("admin-crear-denuncia")]
    public IActionResult CrearDenuncia() => View(new CrearDenunciaViewModel());

    [HttpPost("admin-crear-denuncia")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> CrearDenuncia(CrearDenunciaViewModel vm, IFormFile? foto)
    {
        if (!ModelState.IsValid)
            return EsAjax() ? ValidationProblem(ModelState) : View(vm);
        try
        {
            if (User.IsInRole(Roles.AdminArea))
            {
                var categoria = User.FindFirst("categoria")?.Value;
                if (!string.IsNullOrWhiteSpace(categoria)) vm.Categoria = categoria;
            }
            var denuncia = await _denuncias.CrearAdministradorAsync(User.UsuarioId()!.Value, vm, foto);
            if (denuncia == null) return NotFound();
            return Redirect($"/admin-detalle/{denuncia.Id}");
        }
        catch (AplicacionException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return EsAjax() ? ValidationProblem(ModelState) : View(vm);
        }
    }

    private bool EsAjax() =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    [HttpGet("admin-duplicados")]
    public async Task<IActionResult> Duplicados(
        [FromServices] IDuplicadoService duplicados,
        int? par)
    {
        var esGeneral = User.IsInRole(Roles.AdminGeneral);
        var categoria = User.FindFirst("categoria")?.Value;
        var pendientes = await duplicados.ContarPendientesAsync(esGeneral, categoria);

        ParDuplicado? actual = null;
        if (par.HasValue)
        {
            actual = await duplicados.ObtenerParAutorizadoAsync(par.Value, esGeneral, categoria);
            if (actual == null) return NotFound();
            if (actual.Estado != EstadosParDuplicado.Pendiente) return RedirectToAction(nameof(Duplicados));
        }
        else if (pendientes > 0)
        {
            actual = (await duplicados.ListarPendientesAsync(esGeneral, categoria, 1, 1)).FirstOrDefault();
        }

        if (actual == null)
        {
            return View(new DuplicadosViewModel { Pendientes = pendientes });
        }

        var evidencia1 = actual.DenunciaA.Evidencias
            .OrderByDescending(x => x.FechaCreacion)
            .FirstOrDefault();
        var reporte1 = new ReporteDuplicadoViewModel
        {
            Id = actual.DenunciaA.Id,
            Ticket = actual.DenunciaA.Ticket,
            Categoria = actual.DenunciaA.Categoria,
            Prioridad = actual.DenunciaA.Prioridad,
            FechaRelativa = FechaRelativa(actual.DenunciaA.FechaCreacion),
            Direccion = actual.DenunciaA.Direccion,
            DireccionAutomatica = actual.DenunciaA.DireccionAutomatica,
            Descripcion = actual.DenunciaA.Descripcion,
            FotoEvidencia = evidencia1 == null ? null : $"/evidencias/{evidencia1.Id}"
        };
        var evidencia2 = actual.DenunciaB.Evidencias
            .OrderByDescending(x => x.FechaCreacion)
            .FirstOrDefault();
        var reporte2 = new ReporteDuplicadoViewModel
        {
            Id = actual.DenunciaB.Id,
            Ticket = actual.DenunciaB.Ticket,
            Categoria = actual.DenunciaB.Categoria,
            Prioridad = actual.DenunciaB.Prioridad,
            FechaRelativa = FechaRelativa(actual.DenunciaB.FechaCreacion),
            Direccion = actual.DenunciaB.Direccion,
            DireccionAutomatica = actual.DenunciaB.DireccionAutomatica,
            Descripcion = actual.DenunciaB.Descripcion,
            FotoEvidencia = evidencia2 == null ? null : $"/evidencias/{evidencia2.Id}"
        };

        var nivel = actual.Puntaje >= 85 ? "alta" : actual.Puntaje >= 70 ? "media" : "baja";
        return View(new DuplicadosViewModel
        {
            Par = actual,
            Reporte1 = reporte1,
            Reporte2 = reporte2,
            Pendientes = pendientes,
            Puntaje = actual.Puntaje,
            NivelCoincidencia = nivel,
            DistanciaMetros = actual.DistanciaMetros
        });
    }

    [HttpPost("admin-duplicados/separar")]
    public async Task<IActionResult> MantenerSeparadas(
        [FromServices] IDuplicadoService duplicados,
        int parId)
    {
        var esGeneral = User.IsInRole(Roles.AdminGeneral);
        var categoria = User.FindFirst("categoria")?.Value;
        var autorizado = await duplicados.ObtenerParAutorizadoAsync(parId, esGeneral, categoria);
        if (autorizado == null) return NotFound();

        var resultado = await duplicados.MantenerSeparadasAsync(parId, User.UsuarioId()!.Value);
        if (resultado.Estado == "YaResuelto")
            TempData["Aviso"] = "Este par ya fue resuelto por otro administrador.";
        else
            TempData["Exito"] = "Los reportes se mantuvieron como casos separados.";
        return await RedirigirAlSiguienteDuplicadoAsync(duplicados);
    }

    [HttpPost("admin-duplicados/marcar")]
    public async Task<IActionResult> MarcarComoDuplicado(
        [FromServices] IDuplicadoService duplicados,
        int parId)
    {
        var esGeneral = User.IsInRole(Roles.AdminGeneral);
        var categoria = User.FindFirst("categoria")?.Value;
        var autorizado = await duplicados.ObtenerParAutorizadoAsync(parId, esGeneral, categoria);
        if (autorizado == null) return NotFound();

        var resultado = await duplicados.ResolverComoDuplicadoAsync(parId, User.UsuarioId()!.Value);
        if (resultado.Estado == "YaResuelto")
            TempData["Aviso"] = "Este par ya fue resuelto por otro administrador.";
        else
            TempData["Exito"] = "Los reportes fueron marcados como duplicados.";
        return await RedirigirAlSiguienteDuplicadoAsync(duplicados);
    }

    [HttpGet("admin-mapa")]
    public async Task<IActionResult> Mapa()
    {
        var denuncias = await _denuncias.MapaAsync(
            User.IsInRole(Roles.AdminGeneral),
            User.FindFirst("categoria")?.Value);
        return View(denuncias);
    }

    [HttpGet("admin-reportes")]
    public async Task<IActionResult> Reportes()
    {
        var vm = await _denuncias.ReportesAsync(
            User.IsInRole(Roles.AdminGeneral),
            User.FindFirst("categoria")?.Value);
        return View(vm);
    }

    // ------------------------------------------------- Usuarios (solo general)
    [Authorize(Policy = Politicas.SoloAdminGeneral)]
    [HttpGet("admin-usuarios")]
    public async Task<IActionResult> Usuarios(int pagina = 1, int tamano = 10)
    {
        var vm = await ConstruirAsync(pagina, tamano);
        vm.Exito = TempData["Exito"] as string;
        vm.Error = TempData["Error"] as string;
        return View(vm);
    }

    [Authorize(Policy = Politicas.SoloAdminGeneral)]
    [HttpPost("admin-usuarios")]
    public async Task<IActionResult> Usuarios(CrearAdministradorViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            var paginaVm = await ConstruirAsync();
            paginaVm.Error = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault();
            paginaVm.Nombre = vm.Nombre;
            paginaVm.Dui = vm.Dui;
            paginaVm.Categoria = vm.Categoria;
            return View(paginaVm);
        }
        if (!DuiValidator.EsValido(vm.Dui))
        {
            var paginaVm = await ConstruirAsync();
            paginaVm.Error = "El DUI no tiene un dígito verificador válido.";
            paginaVm.Nombre = vm.Nombre;
            paginaVm.Dui = vm.Dui;
            paginaVm.Categoria = vm.Categoria;
            return View(paginaVm);
        }

        var res = await _auth.CrearAdministradorAreaAsync(
            vm.Nombre,
            vm.Dui,
            vm.Password,
            vm.Categoria);
        if (res.Exito)
        {
            await _auditoria.RegistrarAsync(
                "crear_admin_area",
                "Administrador",
                vm.Dui,
                User.UsuarioId(),
                Roles.AdminGeneral,
                IpCliente());
            TempData["Exito"] = "Usuario creado. Ya puede iniciar sesión en el portal administrativo.";
            return RedirectToAction(nameof(Usuarios));
        }

        var paginaError = await ConstruirAsync();
        paginaError.Error = res.Error;
        paginaError.Nombre = vm.Nombre;
        paginaError.Dui = vm.Dui;
        paginaError.Categoria = vm.Categoria;
        return View(paginaError);
    }

    [Authorize(Policy = Politicas.SoloAdminGeneral)]
    [HttpPost("admin-usuarios/eliminar")]
    public async Task<IActionResult> EliminarUsuario(int id)
    {
        var admin = await _admins.ObtenerPorIdAsync(id);
        // Solo se eliminan administradores de área; el general no se puede borrar.
        if (admin != null && admin.Rol == RolAdministrador.Area)
        {
            await using var tx = await _db.Database.BeginTransactionAsync();
            var usuario = await _userManager.FindByNameAsync(admin.Dui);
            if (usuario != null)
            {
                var resultado = await _userManager.DeleteAsync(usuario);
                if (!resultado.Succeeded)
                {
                    TempData["Error"] = "No se pudo eliminar el usuario de Identity.";
                    return RedirectToAction(nameof(Usuarios));
                }
            }
            await _admins.EliminarAsync(admin);
            await _auditoria.RegistrarAsync(
                "eliminar_admin_area",
                "Administrador",
                id.ToString(),
                User.UsuarioId(),
                Roles.AdminGeneral,
                IpCliente());
            await tx.CommitAsync();
            TempData["Exito"] = "El usuario fue eliminado.";
        }
        else
        {
            TempData["Error"] = "No se encontró un administrador de área que pueda eliminarse.";
        }
        return RedirectToAction(nameof(Usuarios));
    }

    [Authorize(Policy = Politicas.SoloAdminGeneral)]
    [HttpPost("admin-usuarios/restablecer")]
    public async Task<IActionResult> RestablecerPasswordUsuario(int id, string nuevaPassword)
    {
        var admin = await _admins.ObtenerPorIdAsync(id);
        if (admin == null || admin.Rol != RolAdministrador.Area)
        {
            TempData["Error"] = "No se encontró un administrador de área para restablecer.";
            return RedirectToAction(nameof(Usuarios));
        }

        var res = await _auth.RestablecerPasswordAdministradorAsync(id, nuevaPassword);
        if (res.Exito)
        {
            await _auditoria.RegistrarAsync(
                "restablecer_password_admin",
                "Administrador",
                id.ToString(),
                User.UsuarioId(),
                Roles.AdminGeneral,
                IpCliente());
            TempData["Exito"] = "Contraseña restablecida.";
        }
        else TempData["Error"] = res.Error;
        return RedirectToAction(nameof(Usuarios));
    }

    [HttpGet("admin-mi-cuenta")]
    public async Task<IActionResult> MiCuenta()
    {
        var admin = await _admins.ObtenerPorIdAsync(User.UsuarioId() ?? 0);
        if (admin == null) return Redirect("/login");
        return View(new AdminMiCuentaViewModel
        {
            NombreCompleto = admin.NombreCompleto,
            Dui = admin.Dui,
            Categoria = admin.Categoria,
            Exito = TempData["Exito"] as string,
            Error = TempData["Error"] as string
        });
    }

    [HttpPost("admin-mi-cuenta/password")]
    public async Task<IActionResult> CambiarMiPassword(string actual, string nueva, string confirmar)
    {
        if (nueva != confirmar)
        {
            TempData["Error"] = "Las contraseñas nuevas no coinciden.";
            return RedirectToAction(nameof(MiCuenta));
        }

        var res = await _auth.CambiarPasswordAdministradorAsync(
            User.UsuarioId()!.Value,
            actual,
            nueva);
        if (!res.Exito)
        {
            TempData["Error"] = res.Error;
            return RedirectToAction(nameof(MiCuenta));
        }

        await _auditoria.RegistrarAsync(
            "cambio_password",
            "Administrador",
            User.UsuarioId()?.ToString(),
            User.UsuarioId(),
            User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value,
            IpCliente());
        await HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        return Redirect("/login");
    }

    [Authorize(Policy = Politicas.SoloAdminGeneral)]
    [HttpGet("admin-auditoria")]
    public async Task<IActionResult> Auditoria(int pagina = 1, int tamano = 20)
    {
        pagina = Math.Max(pagina, 1);
        tamano = Math.Clamp(tamano, 1, 100);
        var query = _db.AuditoriaEventos.AsNoTracking();
        var total = await query.CountAsync();
        var eventos = await query
            .OrderByDescending(x => x.FechaUtc)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToListAsync();
        return View(new AuditoriaViewModel
        {
            Eventos = eventos,
            Pagina = pagina,
            Tamano = tamano,
            Total = total
        });
    }

    private string IpCliente() =>
        HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";

    private async Task<IActionResult> RedirigirAlSiguienteDuplicadoAsync(IDuplicadoService duplicados)
    {
        var esGeneral = User.IsInRole(Roles.AdminGeneral);
        var categoria = User.FindFirst("categoria")?.Value;
        var siguientes = await duplicados.ListarPendientesAsync(esGeneral, categoria, 1, 1);
        var siguiente = siguientes.FirstOrDefault();
        return siguiente == null
            ? RedirectToAction(nameof(Duplicados))
            : RedirectToAction(nameof(Duplicados), new { par = siguiente.Id });
    }

    private static string FechaRelativa(DateTime fecha)
    {
        var local = fecha.EnHoraElSalvador();
        var hoy = DateTime.UtcNow.EnHoraElSalvador().Date;
        var dia = local.Date;
        var prefijo = dia == hoy
            ? "Hoy"
            : dia == hoy.AddDays(-1)
                ? "Ayer"
                : local.ToString("dd/MM/yyyy");
        return $"{prefijo}, {local:hh:mm tt}";
    }

    private async Task<AdminUsuariosViewModel> ConstruirAsync(int pagina = 1, int tamano = 10)
    {
        var general = await _admins.ObtenerPorIdAsync(User.UsuarioId() ?? 0);
        var todos = await _admins.ListarAreaAsync();
        pagina = Math.Max(pagina, 1);
        tamano = Math.Clamp(tamano, 1, 50);
        var visibles = todos
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToList();
        return new AdminUsuariosViewModel
        {
            Administradores = visibles,
            Pagina = pagina,
            Tamano = tamano,
            Total = todos.Count,
            AdminGeneralNombre = general?.NombreCompleto ?? User.NombreCompleto(),
            AdminGeneralDui = general?.Dui ?? ""
        };
    }
}
