# Documentación de Seguridad - Etapa 4

## Implementación

ASP.NET Identity administra usuarios, roles, contraseñas y bloqueo de cuentas. Los usuarios usan el DUI como nombre de usuario y conservan nombre, categoría y estado activo. Los roles se mantienen como Ciudadano, AdminGeneral y AdminArea.

La autorización usa políticas para separar ciudadano, administradores y permisos de categoría. El AdminArea solo gestiona su categoría; el AdminGeneral conserva acceso global.

La API `/api/*` usa JWT HS256 con issuer, audience, firma, expiración y ClockSkew configurables. Las vistas MVC usan cookies HttpOnly de Identity. Las rutas API no aceptan cookies.

Los formularios MVC usan antiforgery global y una cookie propia. Las llamadas fetch deben incluir `RequestVerificationToken`.

Razor escapa los datos del usuario. No se encontraron `innerHTML`, `@Html.Raw` ni scripts en línea que procesen datos. Se agregaron CSP, frame denial, nosniff, Referrer-Policy y Permissions-Policy.

Las entradas usan DataAnnotations y validación de DUI con dígito verificador. Las evidencias se limitan por tamaño y se validan por tipo y firma JPEG/PNG.

Serilog escribe a consola y a archivos diarios con retención de 14 días. Las respuestas incluyen CorrelationId. Las excepciones API producen ProblemDetails y las páginas MVC muestran un error amigable.

## Tabla OWASP

| Riesgo OWASP relevante | Control aplicado |
|---|---|
| Control de acceso | Identity, políticas, roles, autorización por categoría y 404 para recursos ajenos |
| Fallas criptográficas | PasswordHasher de Identity, hashes de token, JWT firmado, secretos fuera del repositorio |
| Inyección | EF Core parametrizado, Razor escapado, sin SQL dinámico ni innerHTML |
| Configuración insegura | Cookies Secure/HttpOnly, CSP, HSTS, headers restrictivos y secretos externos |
| Autenticación | Identity, lockout, mensajes genéricos, SecurityStamp y tokens de recuperación |
| Manejo de errores | CorrelationId, IExceptionHandler, ProblemDetails y vistas MVC |

## Prueba manual

| Caso | Resultado esperado |
|---|---|
| CSRF POST sin token | HTTP 400 |
| XSS con script en descripción | El script aparece como texto |
| Abrir `/admin-dashboard` sin sesión | Redirección a `/login` |
| Ciudadano abre `/admin-*` | 403 |
| `/api/auth/me` sin token | 401 JSON |
| Ciudadano solicita endpoint de administración | 403 |
| Login incorrecto cinco veces | Lockout por 15 minutos |
| Más de diez intentos por IP | HTTP 429 |
| Página de error | Vista amable y CorrelationId |
| `/health` con SQL disponible | Estado Healthy |
| Revisar `logs/sistemas-denuncias-*.log` | Archivos diarios sin contraseñas ni tokens |

## Evidencias sugeridas

Capturar pantalla del login, bloqueo, acceso denegado, 401/403 JSON, contador de rate limiting, cabeceras HTTP, panel de auditoría, `/health`, archivos de log y validación XSS.
