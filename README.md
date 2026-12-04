# SistemasDenuncias — Fase 4

ASP.NET Core MVC (.NET 10) + EF Core 10 (SQL Server LocalDB).
El proyecto integra autenticación por roles, catálogos, API REST protegida con JWT, persistencia de denuncias e interfaz ciudadana y administrativa.

---

## Funcionalidad

### Autenticación y catálogos
* Entidades: `Ciudadano`, `Administrador`, `TokenRecuperacion`, `IntentoAutenticacion`.
* Fluent API con índices únicos en DUI/Correo y restricción SQL Check para administradores de área.
* Autenticación por cookies (30 min sliding expiration), roles (`Ciudadano`, `AdminGeneral`, `AdminArea`).
* `PasswordHasher<T>`, protección de fuerza bruta (5 intentos / 15 min), seeder de AdminGeneral.
* Entidades: `Categoria`, `Departamento`, `Estado` (con `Orden` y `EsFinal`), `Prioridad` (con `Nivel` y `TiempoRespuestaHoras`).
* Configuraciones Fluent API en `Data/Configurations/` con nombres únicos e índices.
* Capa base genérica y transaccional: `IRepository<T>`, `Repository<T>`, `IUnitOfWork` y `UnitOfWork` registrados en DI.
* Servicio `ICatalogoService` y `CatalogoService` con validación de nombre único y manejo de errores.
* Semillas de datos automáticas en `DbSeeder.cs` para categorías, departamentos, estados y prioridades.
* Pantalla administrativa `/admin-catalogos` con gestión por pestañas, altas, edición y activación/desactivación.
* Entrega dinámica de catálogos en vistas (`CrearDenuncia.cshtml`, `Detalle.cshtml`, `Dashboard.cshtml`, `Mapa.cshtml`).
* El documento técnico de Fase 3 está en `docs/Documento_Arquitectura_y_Base_de_Datos_Etapa3.md`.

### Servicios web de Fase 4
* API REST para crear, consultar, actualizar, retirar lógicamente y relacionar denuncias duplicadas.
* JWT para la API; las vistas MVC mantienen autenticación por cookies. Los permisos se limitan por rol, titularidad ciudadana y categoría asignada al administrador de área.
* Historial de estados y cambios; evidencias JPG/PNG de hasta 10 MB almacenadas bajo `App_Data/uploads`, no en `wwwroot`.
* La interfaz ciudadana y administrativa consume la API; los datos de denuncias ya no se almacenan en `localStorage`.
* Swagger en `/swagger` durante Development; rutas `/health` y `/health/ready`.

---

## Primeros pasos (en tu computadora)

1. Abre `SistemasDenuncias.csproj` en Visual Studio (requiere SDK de .NET 10 o compatible).
2. Restaura paquetes NuGet (`dotnet restore`).
3. Contraseña del administrador general (en terminal o Administrador de Paquetes):
   ```bash
   dotnet user-secrets set "SeedAdminGeneral:Password" "TuContraseñaSegura123!"
   ```
4. El repositorio apunta a la LocalDB `SistemasDenuncias`. Si usas una copia antigua de esta base de las fases anteriores, respáldala y ejecuta `Migrations/Scripts/AdoptExistingDatabaseFase4.sql` en SQL Server Management Studio con `SistemasDenuncias` seleccionada. El script valida el historial y el esquema esperado, conserva usuarios y catálogos, y se detiene sin cambios si ya hay denuncias, evidencias o historial que requieran una migración de datos específica. Después ejecuta `dotnet ef database update`.

   Para una base vacía nueva, configura un nombre distinto antes de migrar. En PowerShell:
   ```powershell
   $env:ConnectionStrings__DefaultConnection = "Server=(localdb)\MSSQLLocalDB;Database=DenunciasSV_Fase4_Test;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
   dotnet ef database update
   ```
5. Configura la contraseña inicial mediante User Secrets o la variable `SeedAdminGeneral__Password` y ejecuta `dotnet run`. `DbSeeder.cs` siembra catálogos y, si la contraseña está configurada, el administrador general inicial.
6. Ejecuta las pruebas automatizadas con `dotnet test .\Tests\SistemasDenuncias.Tests.csproj`.

Para una prueba segura usa un nombre de base nuevo y configura la cadena de conexión y la contraseña en variables de entorno. La guía completa de pruebas y despliegue está en [docs/Guia_Despliegue_Fase4.md](docs/Guia_Despliegue_Fase4.md).

---

## Estructura de Capas y Dónde está cada cosa

| Componente | Ubicación en el Proyecto |
|---|---|
| **Modelos de Dominio** | `Models/` (`Ciudadano`, `Administrador`, `Categoria`, `Departamento`, `Estado`, `Prioridad`, etc.) |
| **Mapeo Fluent API** | `Data/Configurations/` (cada entidad tiene su clase desacoplada) |
| **Capa de Persistencia** | `Data/ApplicationDbContext.cs`, `Data/DbSeeder.cs` |
| **Patrón Repositorio y UoW** | `Repositories/` (`IRepository<T>`, `Repository<T>`, `IUnitOfWork`, `UnitOfWork`) |
| **Servicios de Negocio** | `Services/` (`IAuthService`, `AuthService`, `ICatalogoService`, `CatalogoService`) |
| **Servicios de denuncias** | `Services/DenunciaService.cs` |
| **Pruebas automatizadas** | `Tests/` |
| **Controladores MVC y API** | `Controllers/` (`AccountController`, `CiudadanoController`, `AdminController`, `CatalogosController`, `DenunciasApiController`, `ApiAuthController`) |
| **Vistas y Layouts** | `Views/` (`Views/Catalogos/`, `Views/Admin/`, `Views/Ciudadano/`, `Views/Shared/`) |
| **Documentación Técnica** | `docs/Documento_Arquitectura_y_Base_de_Datos_Etapa3.md` |

## Endpoints principales

* `POST /api/auth/token`: autentica credenciales y devuelve un JWT.
* `GET /api/catalogos/opciones`: listas activas de catálogos.
* `/api/denuncias`: operaciones REST de denuncias, evidencia, historial y duplicados.
* `/health` y `/health/ready`: estado del proceso y conectividad de la base de datos.

El despliegue público requiere que el equipo configure servidor, base SQL Server, HTTPS y secretos. No se han creado commits ni se ha publicado esta versión.
