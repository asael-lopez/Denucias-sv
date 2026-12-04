# SistemasDenuncias

Sistema web MVC para registrar, revisar y dar seguimiento a denuncias ciudadanas de la Alcaldía Municipal de Soyapango.

## Tecnologías

- ASP.NET Core MVC con .NET 10 y C#
- Entity Framework Core 10
- SQL Server LocalDB en desarrollo
- ASP.NET Core Identity PasswordHasher
- Authentication por cookies HttpOnly
- Razor, CSS y JavaScript
- xUnit y SQLite en memoria para pruebas

## Requisitos

- Windows con SQL Server LocalDB
- SDK de .NET 10
- Visual Studio 2022/2026 o VS Code
- Acceso a Internet para restaurar paquetes NuGet

## Configuración inicial

Desde la carpeta del proyecto:

```powershell
cd "C:\Users\Quick_SPCS\OneDrive\Desktop\PROYECTOS-ASAEL\DAS-FINAL-PERFECTO\Denucias-sv"
dotnet restore
```

Define los secretos locales fuera del repositorio. Usa contraseñas propias, largas y distintas; no copies credenciales de ejemplo:

```powershell
dotnet user-secrets set "SeedAdminGeneral:Password" "<contraseña-del-admin-general>"
dotnet user-secrets set "SeedDemo:Password" "<contraseña-de-las-cuentas-demo>"
dotnet user-secrets set "JwtSettings:SecretKey" "<secreto-aleatorio-de-al-menos-32-bytes>"
```

`SeedDemo:Password` habilita los ciudadanos demostrativos `12345678-4` y `87654321-0` y sus denuncias de ejemplo. El admin general usa el DUI definido por `SeedAdminGeneral:Dui` en `appsettings.json`. Las contraseñas deben tener entre 12 y 72 caracteres.

También se pueden establecer como variables de entorno usando doble guion bajo, por ejemplo `SeedAdminGeneral__Password`, `SeedDemo__Password`, `JwtSettings__SecretKey` y `Email__Password`. No guardes valores reales en `appsettings.json`.

El DUI semilla actual está en `appsettings.json`. Debe cumplir el algoritmo de dígito verificador:

- Multiplicar los ocho dígitos por `9, 8, 7, 6, 5, 4, 3, 2`.
- Sumar los productos.
- El dígito es `(10 - suma % 10) % 10`.

Para configurar correo SMTP, usa secretos separados:

```powershell
dotnet user-secrets set "Email:SmtpHost" "smtp.example.com"
dotnet user-secrets set "Email:SmtpPort" "587"
dotnet user-secrets set "Email:User" "usuario@example.com"
dotnet user-secrets set "Email:Password" "contraseña"
dotnet user-secrets set "Email:Sender" "no-reply@example.com"
dotnet user-secrets set "Email:EnableSsl" "true"
```

## Base de datos y ejecución

El motor de base de datos es **SQL Server** (LocalDB en desarrollo) y la base se llama **`DAS-BASE`**.

### Cadena de conexión

Definida en `Denucias-sv/appsettings.json`:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=DAS-BASE;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
}
```

- `Server`: instancia del motor. En desarrollo se usa `(localdb)\MSSQLLocalDB`.
- `Database`: nombre de la base. Debe coincidir con el script `DAS-BASE.sql`.
- `Trusted_Connection=True`: autenticación de Windows (sin usuario/contraseña).
- `TrustServerCertificate=True`: evita errores de certificado en LocalDB.
- Si usas una instancia con autenticación SQL, reemplaza por `User Id=...;Password=...`.

### Restaurar la base DAS-BASE (desde cero)

La raíz del repositorio incluye el archivo **`DAS-BASE.sql`** (estructura de migraciones + datos) en:

```
C:\Users\Quick_SPCS\OneDrive\Desktop\PROYECTOS-ASAEL\DAS-FINAL-PERFECTO\DAS-BASE.sql
```

Restáuralo con `sqlcmd` (el flag `-I` activa `QUOTED_IDENTIFIER`, requerido por los índices filtrados de Identity):

```powershell
cd "C:\Users\Quick_SPCS\OneDrive\Desktop\PROYECTOS-ASAEL\DAS-FINAL-PERFECTO"
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -I -f 65001 -i "DAS-BASE.sql"
```

`DAS-BASE.sql` crea la base (`CREATE DATABASE [DAS-BASE]`) si no existe, aplica todo el esquema de forma idempotente e inserta los datos. Alternativa con gestión de migraciones EF Core:

```powershell
cd "C:\Users\Quick_SPCS\OneDrive\Desktop\PROYECTOS-ASAEL\DAS-FINAL-PERFECTO\Denucias-sv"
dotnet ef database update
```

> Si necesitas recrear la base desde cero, elimina primero: `sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -Q "DROP DATABASE [DAS-BASE]"` y vuelve a ejecutar el restore.

### Ejecutar en Development

```powershell
cd "C:\Users\Quick_SPCS\OneDrive\Desktop\PROYECTOS-ASAEL\DAS-FINAL-PERFECTO\Denucias-sv"
dotnet run
```

Direcciones predeterminadas:

- `https://localhost:7100`
- `http://localhost:5100`

Health check de la base de datos: `https://localhost:7100/health`

### Ubicación de una denuncia

Al seleccionar un punto del mapa o usar el GPS, el formulario intenta obtener una dirección aproximada mediante OpenStreetMap. La consulta puede tardar o no estar disponible; en ambos casos el ciudadano debe escribir la dirección exacta manualmente. El sistema guarda por separado ambas direcciones y las muestra al personal administrativo.

## Roles y permisos

| Rol | Permisos |
|---|---|
| Ciudadano | Crear denuncias, ver solo sus casos y actualizar perfil/contraseña |
| Administrador de área | Ver y gestionar solo denuncias de su categoría |
| Administrador general | Ver todas las denuncias, administrar usuarios, auditoría y restablecer contraseñas |

El ciudadano solo puede abrir sus propios tickets. Si solicita una denuncia ajena, la respuesta es `404`.

## Pruebas

Desde la raíz del proyecto padre:

```powershell
dotnet test
```

O desde el proyecto de pruebas:

```powershell
cd "C:\Users\Quick_SPCS\OneDrive\Desktop\PROYECTOS-ASAEL\DAS-FINAL-PERFECTO\SistemasDenuncias.Tests"
dotnet test
```

Las pruebas cubren login, bloqueo, login unificado, tokens de recuperación, DUI, duplicados, autorización de datos y cambios de estado.

## Estructura

- `Controllers/`: endpoints MVC y rutas
- `Models/`: entidades y roles
- `Data/Configurations/`: configuración EF Core
- `Repositories/`: acceso básico a entidades
- `Services/`: autenticación, denuncias, correo y auditoría
- `ViewModels/`: datos validados para vistas y POST
- `Views/`: vistas Razor
- `wwwroot/`: CSS, imágenes y JavaScript
- `Migrations/`: historial de migraciones EF Core
- `SistemasDenuncias.Tests/`: pruebas xUnit

## Seguridad

- Bloqueo de login: cinco intentos por DUI durante quince minutos
- Rate limiting por IP en login, registro y recuperación
- Contraseñas con 12–72 caracteres y PasswordHasher
- Cookies HttpOnly con expiración e invalidación por cambio de contraseña
- Tokens de recuperación hasheados con SHA-256
- Antiforgery habilitado para POST
- CSP, `X-Content-Type-Options`, `X-Frame-Options` y Referrer-Policy
- Auditoría de eventos sensibles

## Limitaciones conocidas

- El SMTP requiere credenciales configuradas por secretos o variables de entorno.
- En Development se puede mostrar el enlace de recuperación sin correo configurado.
- Los archivos de evidencia se almacenan localmente en `wwwroot/uploads/denuncias`.
- SQL Server LocalDB es el motor previsto para desarrollo en Windows.
- Las coordenadas y PDFs usan datos del servidor, no localStorage.

