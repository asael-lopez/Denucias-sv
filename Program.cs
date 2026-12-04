using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SistemasDenuncias.Data;
using SistemasDenuncias.Models;
using SistemasDenuncias.Repositories;
using SistemasDenuncias.Services;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsProduction())
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString)
        || connectionString.Contains("(localdb)", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "Production requires a configured SQL Server connection string; LocalDB is development-only.");
    }

    if (string.IsNullOrWhiteSpace(builder.Configuration["SeedAdminGeneral:Password"]))
    {
        throw new InvalidOperationException(
            "Configure SeedAdminGeneral:Password as an environment secret before starting in Production.");
    }

    var evidenceDirectory = builder.Configuration["EvidenceStorage:Directory"];
    if (string.IsNullOrWhiteSpace(evidenceDirectory) || !Path.IsPathFullyQualified(evidenceDirectory))
    {
        throw new InvalidOperationException(
            "Configure EvidenceStorage:Directory as an absolute persistent path before starting in Production.");
    }
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "SistemasDenuncias";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "SistemasDenuncias.Client";
var configuredJwtKey = builder.Configuration["Jwt:SigningKey"];
if (builder.Environment.IsProduction() && string.IsNullOrWhiteSpace(configuredJwtKey))
    throw new InvalidOperationException("Configure Jwt:SigningKey with at least 32 characters as an environment secret.");
if (!string.IsNullOrEmpty(configuredJwtKey) && Encoding.UTF8.GetByteCount(configuredJwtKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 UTF-8 bytes.");
var jwtKey = string.IsNullOrEmpty(configuredJwtKey)
    ? RandomNumberGenerator.GetBytes(64)
    : Encoding.UTF8.GetBytes(configuredJwtKey);
var jwtTokens = new JwtTokenService(jwtKey, jwtIssuer, jwtAudience, TimeSpan.FromMinutes(20));

// MVC (con antiforgery automático en todos los POST)
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Sistema de Denuncias Ciudadanas",
        Version = "v1",
        Description = "API REST para autenticación, catálogos y gestión de denuncias."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Envía el token obtenido en POST /api/auth/token como Bearer {token}."
    });
    options.OperationFilter<SwaggerAuthorizeOperationFilter>();
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("token", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// Base de datos (SQL Server LocalDB)
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Repositorios y servicios
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<ICiudadanoRepository, CiudadanoRepository>();
builder.Services.AddScoped<IAdministradorRepository, AdministradorRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICatalogoService, CatalogoService>();
builder.Services.AddScoped<IDenunciaService, DenunciaService>();
builder.Services.AddSingleton<IJwtTokenService>(jwtTokens);
builder.Services.AddScoped<IPasswordHasher<Ciudadano>, PasswordHasher<Ciudadano>>();
builder.Services.AddScoped<IPasswordHasher<Administrador>, PasswordHasher<Administrador>>();

// Sesión por cookies: vence a los 30 minutos de inactividad
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        options.Cookie.Name = "SistemasDenuncias.Auth";
        options.Cookie.HttpOnly = true;
        // La cookie viaja solo por HTTPS en producción; en Development se relaja para poder probar en HTTP.
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/acceso-denegado";

        // Las rutas /admin-* mandan al login administrativo; las demás, al ciudadano.
        options.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return ctx.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Title = "Se requiere autenticación.",
                    Status = StatusCodes.Status401Unauthorized
                });
            }
            var esAdmin = ctx.Request.Path.Value!.StartsWith("/admin-", StringComparison.OrdinalIgnoreCase);
            ctx.Response.Redirect(esAdmin ? "/admin-login" : "/login");
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return ctx.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Title = "No tienes autorización para realizar esta operación.",
                    Status = StatusCodes.Status403Forbidden
                });
            }
            ctx.Response.Redirect(options.AccessDeniedPath);
            return Task.CompletedTask;
        };
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = jwtTokens.CrearParametrosValidacion();
        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                if (context.Response.HasStarted) return;
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Title = "Se requiere un token Bearer válido.",
                    Status = StatusCodes.Status401Unauthorized,
                    Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier }
                });
            },
            OnForbidden = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Title = "No tienes autorización para realizar esta operación.",
                    Status = StatusCodes.Status403Forbidden,
                    Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier }
                });
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ApiCitizen", policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Ciudadano));
    options.AddPolicy("ApiAdmin", policy => policy.RequireAuthenticatedUser().RequireRole(Roles.AdminGeneral, Roles.AdminArea));
    options.AddPolicy("ApiAdminGeneral", policy => policy.RequireAuthenticatedUser().RequireRole(Roles.AdminGeneral));
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(errorApplication =>
    {
        errorApplication.Run(async context =>
        {
            var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GlobalExceptionHandler");
            if (exception != null)
                logger.LogError(exception, "Unhandled exception for {Method} {Path}; trace {TraceId}.",
                    context.Request.Method, context.Request.Path, context.TraceIdentifier);

            context.Response.Clear();
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Title = "Ocurrió un error inesperado.",
                    Status = StatusCodes.Status500InternalServerError,
                    Extensions = { ["traceId"] = context.TraceIdentifier }
                });
            }
            else
            {
                context.Response.Redirect("/Home/Error");
            }
        });
    });
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    var started = System.Diagnostics.Stopwatch.GetTimestamp();
    try
    {
        await next();
    }
    finally
    {
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("HttpRequests");
        logger.LogInformation("HTTP {Method} {Path} returned {StatusCode} in {ElapsedMilliseconds} ms.",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }
});

app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
        context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
        context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
        context.Response.Headers.TryAdd("Permissions-Policy", "geolocation=(self)");
        return Task.CompletedTask;
    });
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Denuncias API v1"));
}

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
app.MapGet("/health/ready", async (ApplicationDbContext db, CancellationToken cancellationToken) =>
{
    var canConnect = await db.Database.CanConnectAsync(cancellationToken);
    return canConnect
        ? Results.Ok(new { status = "Healthy", database = "Connected" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

// Administrador general inicial (contraseña desde configuración / user-secrets)
await DbSeeder.SeedAsync(app.Services);

app.Run();

public partial class Program { }
