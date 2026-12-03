using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using SistemasDenuncias.Models;
using SistemasDenuncias.Services;
using SistemasDenuncias.ViewModels;
using SistemasDenuncias.Helpers;

namespace SistemasDenuncias.Controllers;

public class AccountController : Controller
{
    private readonly IAuthService _auth;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<AccountController> _logger;
    private readonly IEmailSender _email;
    private readonly IAuditoriaService _auditoria;
    private readonly ICookieSignInService _cookieSignIn;

    public AccountController(
        IAuthService auth,
        IWebHostEnvironment env,
        ILogger<AccountController> logger,
        IEmailSender email,
        IAuditoriaService auditoria,
        ICookieSignInService cookieSignIn)
    {
        _auth = auth;
        _env = env;
        _logger = logger;
        _email = email;
        _auditoria = auditoria;
        _cookieSignIn = cookieSignIn;
    }

    // ===================================================== Ciudadano: login
    [AllowAnonymous]
    [HttpGet("login")]
    public IActionResult Login(string? panel = null, string? returnUrl = null)
    {
        if (User.IsInRole(Roles.AdminGeneral) || User.IsInRole(Roles.AdminArea))
            return Redirect("/admin-dashboard");
        if (User.IsInRole(Roles.Ciudadano)) return Redirect("/home");
        var vm = new LoginPageViewModel
        {
            Panel = panel is "register" or "forgot" ? panel : "login",
            ReturnUrl = returnUrl,
            ExitoLogin = TempData["ExitoLogin"] as string
        };
        return View(vm);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("auth-ip")]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            var errores = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
            return View(new LoginPageViewModel
            {
                Panel = "login",
                ReturnUrl = vm.ReturnUrl,
                Dui = vm.Dui,
                ErrorLogin = errores.FirstOrDefault()
            });
        }
        if (!DuiValidator.EsValido(vm.Dui))
        {
            return View(new LoginPageViewModel
            {
                Panel = "login",
                ReturnUrl = vm.ReturnUrl,
                Dui = vm.Dui,
                ErrorLogin = "El DUI no tiene un dígito verificador válido."
            });
        }

        var res = await _auth.LoginUnificadoAsync(vm.Dui, vm.Password, IpCliente());
        if (!res.Exito)
        {
            return View(new LoginPageViewModel
            {
                Panel = "login",
                ReturnUrl = vm.ReturnUrl,
                Dui = vm.Dui,
                ErrorLogin = res.Error
            });
        }

        if (res.Tipo == TipoCuentaLogin.Ciudadano && res.IdentityUser != null)
        {
            if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
                return LocalRedirect(vm.ReturnUrl);
            return Redirect("/home");
        }

        if (res.Tipo == TipoCuentaLogin.Administrador && res.IdentityUser != null)
        {
            return Redirect("/admin-dashboard");
        }

        return View(new LoginPageViewModel
        {
            Panel = "login",
            ReturnUrl = vm.ReturnUrl,
            Dui = vm.Dui,
            ErrorLogin = "DUI o contraseña incorrectos."
        });
    }

    // ================================================== Ciudadano: registro
    [AllowAnonymous]
    [HttpPost("registro")]
    [EnableRateLimiting("auth-ip")]
    public async Task<IActionResult> Registro(RegistroViewModel vm)
    {
        var pagina = new LoginPageViewModel
        {
            Panel = "register",
            NombreCompleto = vm.NombreCompleto,
            Dui = vm.Dui,
            Correo = vm.Correo
        };

        if (!ModelState.IsValid)
        {
            pagina.ErrorRegistro = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault();
            return View("Login", pagina);
        }
        if (!DuiValidator.EsValido(vm.Dui))
        {
            pagina.ErrorRegistro = "El DUI no tiene un dígito verificador válido.";
            return View("Login", pagina);
        }

        var res = await _auth.RegistrarCiudadanoAsync(
            vm.NombreCompleto,
            vm.Dui,
            vm.Correo,
            vm.NewPassword);
        if (!res.Exito)
        {
            pagina.ErrorRegistro = res.Error;
            return View("Login", pagina);
        }

        TempData["ExitoLogin"] = "Cuenta creada. Ya puedes iniciar sesión con tu DUI y contraseña.";
        return RedirectToAction(nameof(Login));
    }

    // ===================================================== Recuperación
    [AllowAnonymous]
    [HttpPost("recuperar")]
    [EnableRateLimiting("auth-ip")]
    public async Task<IActionResult> Recuperar(RecuperacionViewModel vm)
    {
        var pagina = new LoginPageViewModel
        {
            Panel = "forgot",
            // Mensaje genérico: no revela si el correo existe.
            ExitoRecuperar = "Si el correo está registrado, recibirás las instrucciones para restablecer tu contraseña."
        };
        if (!ModelState.IsValid)
        {
            pagina.Panel = "forgot";
            pagina.ErrorRecuperar = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault();
            return View("Login", pagina);
        }

        var token = await _auth.SolicitarRecuperacionAsync(vm.Correo);

        if (token != null)
        {
            var enlace = Url.Action(nameof(Restablecer), "Account", new { token }, Request.Scheme);
            // TODO (producción): enviar este enlace por correo. Aquí aún no hay transporte SMTP.
            if (_env.IsDevelopment())
            {
                // En Development se registra y se muestra el enlace en pantalla para poder probar.
                _logger.LogInformation("Enlace de recuperación para {Correo}: {Enlace}", vm.Correo, enlace);
                pagina.EnlaceDesarrollo = enlace;
            }
            else
            {
                // Fuera de Development se envía el enlace por SMTP y no se registra en logs.
                _logger.LogInformation("Solicitud de recuperación procesada");
                try
                {
                    await _email.EnviarAsync(
                        vm.Correo,
                        "Restablece tu contraseña",
                        $"Usa este enlace para restablecer tu contraseña: {enlace}");
                }
                catch
                {
                    _logger.LogWarning("No se pudo entregar el correo de recuperación.");
                }
            }
        }
        return View("Login", pagina);
    }

    [AllowAnonymous]
    [HttpGet("restablecer")]
    public async Task<IActionResult> Restablecer(string? token)
    {
        var vm = new RestablecerViewModel
        {
            Token = token ?? "",
            TokenValido = !string.IsNullOrEmpty(token) && await _auth.TokenRecuperacionValidoAsync(token)
        };
        return View(vm);
    }

    [AllowAnonymous]
    [HttpPost("restablecer")]
    public async Task<IActionResult> Restablecer(string? token, string? newPassword, string? confirmPassword)
    {
        var vm = new RestablecerViewModel { Token = token ?? "", TokenValido = true };

        if (newPassword != confirmPassword)
        {
            vm.Error = "Las contraseñas no coinciden.";
            return View(vm);
        }

        var res = await _auth.RestablecerPasswordAsync(token ?? "", newPassword ?? "");
        if (!res.Exito)
        {
            vm.Error = res.Error;
            vm.TokenValido = await _auth.TokenRecuperacionValidoAsync(token ?? "");
            return View(vm);
        }

        TempData["ExitoLogin"] = "Contraseña actualizada. Inicia sesión con tu nueva contraseña.";
        return RedirectToAction(nameof(Login));
    }

    // ============================================== Compatibilidad: ruta antigua
    [AllowAnonymous]
    [HttpGet("admin-login")]
    public IActionResult AdminLogin() => RedirectPermanent("/login");

    [AllowAnonymous]
    [HttpPost("admin-login")]
    public IActionResult AdminLoginPost() => RedirectPermanent("/login");

    // ================================================================ Salir
    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        // La sesión se crea con SignInManager (esquema Identity.Application),
        // por lo que el cierre debe usar el mismo esquema, no "Cookies".
        await HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        return Redirect("/login");
    }

    [AllowAnonymous]
    [HttpGet("acceso-denegado")]
    public IActionResult AccesoDenegado()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    // ============================================================== Helpers
    private async Task IniciarSesionAsync(
        int id,
        string nombre,
        string dui,
        string rol,
        string? categoria = null,
        int passwordVersion = 1)
    {
        var ciudadano = rol == Roles.Ciudadano
            ? new Ciudadano
            {
                Id = id,
                NombreCompleto = nombre,
                Dui = dui,
                PasswordVersion = passwordVersion
            }
            : null;
        if (ciudadano != null)
        {
            await _cookieSignIn.FirmarCiudadanoAsync(HttpContext, ciudadano);
            return;
        }

        await _cookieSignIn.FirmarAdministradorAsync(HttpContext, new Administrador
        {
            Id = id,
            NombreCompleto = nombre,
            Dui = dui,
            Rol = rol == Roles.AdminGeneral
                ? RolAdministrador.General
                : RolAdministrador.Area,
            Categoria = categoria,
            PasswordVersion = passwordVersion
        });
    }

    private string IpCliente() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
}
