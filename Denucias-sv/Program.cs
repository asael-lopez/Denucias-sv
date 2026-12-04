using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;
using SistemasDenuncias.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Reflection;
using Microsoft.OpenApi;
using SistemasDenuncias.Api;
using SistemasDenuncias.Authorization;
using Serilog;
using Serilog.Events;
using SistemasDenuncias.Middleware;
using SistemasDenuncias.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(
        "logs/sistemas-denuncias-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14)
    .CreateLogger();

builder.Host.UseSerilog();

// MVC (con antiforgery automático en todos los POST)
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

// Validación automática de [ApiController]: el 400 de model state se devuelve como
// ProblemDetails con el tipo de contenido "application/problem+json" exigido por la API.
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var problema = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
        };
        problema.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        return new ObjectResult(problema)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" }
        };
    };
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
    options.Cookie.Name = "SistemasDenuncias.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = builder.Environment.IsDevelopment()
        ? SameSiteMode.Lax
        : SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

// Data Protection: se persisten las llaves en disco para que las cookies de
// autenticación y los tokens antiforgery sobrevivan a los reinicios del proceso
// (evita el error "antiforgery token could not be decrypted" y cierres de sesión).
var carpetasLlaves = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "SistemasDenuncias",
    "dp-keys");
Directory.CreateDirectory(carpetasLlaves);
builder.Services
    .AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(carpetasLlaves))
    .SetApplicationName("SistemasDenuncias");

// Base de datos (SQL Server LocalDB)
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services
    .AddIdentity<ApplicationUser, ApplicationRole>(options =>
    {
        options.Password.RequiredLength = 12;
        options.Password.RequiredUniqueChars = 0;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddClaimsPrincipalFactory<ApplicationClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
    options.TokenLifespan = TimeSpan.FromMinutes(30));

var jwtSettings = new JwtSettings();
builder.Configuration.GetSection(JwtSettings.SectionName).Bind(jwtSettings);

var jwtSecretBytes = Encoding.UTF8.GetByteCount(jwtSettings.SecretKey);
if (jwtSecretBytes < 32)
{
    throw new InvalidOperationException(
        "JwtSettings:SecretKey debe existir y tener al menos 32 bytes. " +
        "Configure el secreto con dotnet user-secrets o una variable de entorno.");
}
if (string.IsNullOrWhiteSpace(jwtSettings.Issuer) ||
    string.IsNullOrWhiteSpace(jwtSettings.Audience))
{
    throw new InvalidOperationException(
        "JwtSettings:Issuer y JwtSettings:Audience son obligatorios.");
}

builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection(JwtSettings.SectionName));

var jwtValidationParameters = new TokenValidationParameters
{
    ValidateIssuer = true,
    ValidIssuer = jwtSettings.Issuer,
    ValidateAudience = true,
    ValidAudience = jwtSettings.Audience,
    ValidateLifetime = true,
    ValidateIssuerSigningKey = true,
    IssuerSigningKey = new SymmetricSecurityKey(
        Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
    ClockSkew = TimeSpan.FromMinutes(1)
};

builder.Services
    .AddAuthentication(options =>
    {
        // AddIdentity ya fijó DefaultAuthenticateScheme/DefaultChallengeScheme en
        // "Identity.Application"; hay que reasignarlos al esquema de política para que
        // la autenticación y el reto (challenge) de /api se enruten a JWT y los del resto
        // de la aplicación a la cookie de Identity.
        options.DefaultScheme = "ApiOrCookie";
        options.DefaultAuthenticateScheme = "ApiOrCookie";
        options.DefaultChallengeScheme = "ApiOrCookie";
        options.DefaultForbidScheme = "ApiOrCookie";
    })
    .AddPolicyScheme("ApiOrCookie", "API o cookie", options =>
    {
        options.ForwardDefaultSelector = context =>
            context.Request.Path.StartsWithSegments("/api")
                ? JwtBearerDefaults.AuthenticationScheme
                : IdentityConstants.ApplicationScheme;
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.TokenValidationParameters = jwtValidationParameters;
        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "No autorizado",
                    Detail = "Debes enviar un token Bearer válido."
                }, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Acceso denegado",
                    Detail = "No tienes permisos para acceder al recurso."
                }, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
            }
        };
    });

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "SistemasDenuncias.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/acceso-denegado";
});

// Repositorios y servicios
builder.Services.AddScoped<ICiudadanoRepository, CiudadanoRepository>();
builder.Services.AddScoped<IAdministradorRepository, AdministradorRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IDenunciaRepository, DenunciaRepository>();
builder.Services.AddScoped<IDenunciaService, DenunciaService>();
builder.Services.AddScoped<IParDuplicadoRepository, ParDuplicadoRepository>();
builder.Services.AddScoped<IDuplicadoService, DuplicadoService>();
builder.Services.AddScoped<IAuditoriaService, AuditoriaService>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<ICookieSignInService, CookieSignInService>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IPasswordHasher<Ciudadano>, PasswordHasher<Ciudadano>>();
builder.Services.AddScoped<IPasswordHasher<Administrador>, PasswordHasher<Administrador>>();

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Politicas.SoloAdmins, policy =>
        policy.RequireRole(Roles.AdminGeneral, Roles.AdminArea));
    options.AddPolicy(Politicas.SoloAdminGeneral, policy =>
        policy.RequireRole(Roles.AdminGeneral));
    options.AddPolicy(Politicas.SoloCiudadano, policy =>
        policy.RequireRole(Roles.Ciudadano));
    options.AddPolicy(Politicas.PuedeGestionarCategoria, policy =>
        policy.RequireAuthenticatedUser()
            .AddRequirements(new GestionCategoriaRequirement()));
});
builder.Services.AddScoped<IAuthorizationHandler, GestionCategoriaHandler>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Swagger / OpenAPI: documenta únicamente la API (/api) e incluye el botón "Authorize"
// para autenticar con JWT Bearer. En producción se expone bajo demanda (ver más abajo).
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Sistemas de Denuncias - API",
        Version = "v1",
        Description = "API REST de denuncias ciudadanas de la Alcaldía de Soyapango."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Pega el token JWT obtenido en POST /api/auth/login (sin la palabra 'Bearer')."
    });
    options.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer"),
            new List<string>()
        }
    });

    // Comentarios XML (summary/param/response) del proyecto web.
    var xml = Path.Combine(
        AppContext.BaseDirectory,
        $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(xml)) options.IncludeXmlComments(xml, includeControllerXmlComments: true);

    // El documento expone solo los endpoints de la API (/api); se excluyen las rutas MVC.
    options.DocInclusionPredicate((_, api) =>
        api.RelativePath != null &&
        api.RelativePath.StartsWith("api/", StringComparison.OrdinalIgnoreCase));
});

builder.Services
    .AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            "Demasiados intentos. Espera unos minutos antes de volver a intentarlo.",
            cancellationToken);
    };
    options.AddPolicy("auth-ip", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                AutoReplenishment = true
            }));
});

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();

app.UseStatusCodePages(async statusContext =>
{
    var http = statusContext.HttpContext;
    var statusCode = http.Response.StatusCode;
    if (http.Request.Path.StartsWithSegments("/api"))
    {
        http.Response.ContentType = "application/problem+json";
        await http.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode switch
            {
                StatusCodes.Status401Unauthorized => "No autorizado",
                StatusCodes.Status403Forbidden => "Acceso denegado",
                StatusCodes.Status404NotFound => "Recurso no encontrado",
                _ => "Error"
            },
            Detail = statusCode switch
            {
                StatusCodes.Status401Unauthorized => "Debes autenticarte.",
                StatusCodes.Status403Forbidden => "No tienes permisos para acceder.",
                StatusCodes.Status404NotFound => "Recurso no encontrado.",
                _ => "La solicitud no pudo completarse."
            },
            Extensions =
            {
                ["traceId"] = http.TraceIdentifier,
                ["correlationId"] = http.Items
                    .TryGetValue(CorrelationIdMiddleware.HeaderName, out var correlationId)
                    ? correlationId?.ToString()
                    : http.TraceIdentifier
            }
        }, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
        return;
    }

    http.Response.Redirect($"/EstadoHttp/{statusCode}");
});

// El entorno "Testing" (pruebas de integración HTTP) debe reutilizar el mismo
// manejador de excepciones que Development (GlobalExceptionHandler -> ProblemDetails
// en /api), por lo que no se registra la página /Home/Error.
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/uploads/denuncias"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});
app.UseStaticFiles();
app.Use(async (context, next) =>
{
    // La CSP se relaja únicamente para la UI de Swagger y solo en Development:
    // la interfaz necesita scripts y estilos en línea; el resto de la app no cambia.
    var esSwagger = app.Environment.IsDevelopment() &&
        context.Request.Path.StartsWithSegments("/swagger");
    context.Response.Headers["Content-Security-Policy"] = esSwagger
        ? "default-src 'self'; " +
          "script-src 'self' 'unsafe-inline'; " +
          "style-src 'self' 'unsafe-inline'; " +
          "img-src 'self' data:; " +
          "connect-src 'self'; " +
          "font-src 'self' data:; " +
          "frame-ancestors 'none'; " +
          "base-uri 'self'; " +
          "form-action 'self'"
        : "default-src 'self'; " +
          "script-src 'self'; " +
          "style-src 'self' 'unsafe-inline'; " +
          "img-src 'self' data: blob: https://tile.openstreetmap.org https://*.tile.openstreetmap.org; " +
          "connect-src 'self' https://nominatim.openstreetmap.org; " +
          "font-src 'self' data:; " +
          "frame-ancestors 'none'; " +
          "base-uri 'self'; " +
          "form-action 'self'";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] =
        "camera=(), microphone=(), geolocation=(self), usb=(), payment=(), fullscreen=(self)";
    await next();
});

// Swagger solo en Development; en otros entornos no se expone (ni el JSON ni la UI).
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Sistemas de Denuncias API v1");
        options.DocumentTitle = "API de Denuncias - Soyapango";
    });
}


app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

// Las pruebas crean su propio esquema SQLite y no deben ejecutar migraciones de SQL Server.
if (!app.Environment.IsEnvironment("Testing"))
{
    // Migraciones automáticas: se aplican tanto en Development como en Production al arrancar.
    // En producción esto garantiza que el esquema esté siempre al día sin pasos manuales.
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        logger.LogInformation("Aplicando migraciones pendientes…");
        await db.Database.MigrateAsync();
        logger.LogInformation("Migraciones aplicadas correctamente.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error al aplicar migraciones. La aplicación no puede iniciar.");
        throw;
    }
}

await DbSeeder.SeedAsync(app.Services);

app.Run();

// Declaración parcial pública del punto de entrada para que el proyecto de pruebas
// pueda usar WebApplicationFactory<Program> en las pruebas de integración HTTP.
public partial class Program { }
