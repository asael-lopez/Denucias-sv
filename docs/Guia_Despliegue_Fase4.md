# Guía de despliegue y validación - Fase 4

## Requisitos

- .NET 10 SDK.
- SQL Server o SQL Server LocalDB para desarrollo.
- La cuenta de base de datos debe poder crear y modificar tablas al aplicar migraciones.

## Usar la base existente del repositorio

La configuración local apunta a `SistemasDenuncias`. Para una copia que aún conserva el esquema anterior de Fase 3:

1. Crea y verifica un respaldo antes de cambiar el esquema.
2. En SQL Server Management Studio, conecta a `(localdb)\MSSQLLocalDB`, selecciona `SistemasDenuncias` y ejecuta `Migrations/Scripts/AdoptExistingDatabaseFase4.sql`.
3. El script conserva los usuarios y catálogos existentes y registra la migración de Fase 4. Solo admite esta adopción si todavía no hay denuncias, evidencias ni historial en las tablas de Fase 4; si detecta registros o un esquema distinto, aborta sin aplicar cambios.
4. Ejecuta `dotnet ef database update` y luego `dotnet run`.

En la copia de desarrollo validada, la adopción conservó 3 administradores, 1 ciudadano y los 6 registros de categorías, 4 departamentos, 4 estados y 3 prioridades. Las tablas de denuncias, evidencia e historial estaban vacías. Usa las credenciales ya registradas en esa base; el seeder no reemplaza contraseñas de cuentas existentes.

## Probar localmente con una base aislada

No ejecutes `dotnet ef database update` directamente sobre una base heredada con tablas de catálogos. Si no vas a usar la adopción descrita arriba, usa una base vacía con otro nombre:

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=(localdb)\MSSQLLocalDB;Database=DenunciasSV_Fase4_Test;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
dotnet ef database update
$env:SeedAdminGeneral__Password = "Define-una-clave-local-segura-12+"
dotnet run
```

La contraseña solo configura la cuenta de administrador general local; no uses la clave de ejemplo en un servidor. El seeder crea catálogos y administrador cuando la base ya tiene las migraciones aplicadas. La cadena de conexión y la contraseña deben permanecer fuera del repositorio.
Las pruebas automatizadas de servicio y token se ejecutan con `dotnet test .\Tests\SistemasDenuncias.Tests.csproj`.

Al ejecutar `dotnet run`, visita la URL indicada en la consola. La interfaz MVC conserva la autenticación por cookie; su JavaScript solicita un token JWT de corta duración para acceder a la API REST.

## API y Swagger

En Development, Swagger está disponible en `/swagger`.

| Método | Ruta | Acceso |
|---|---|---|
| `POST` | `/api/auth/token` | Público; valida DUI, contraseña y tipo de cuenta |
| `GET` | `/api/auth/token` | Sesión MVC autenticada; emite JWT para la interfaz |
| `GET` | `/api/catalogos/opciones` | Público; devuelve catálogos activos |
| `GET` | `/api/denuncias` | JWT; lista propia del ciudadano o denuncias visibles para administración |
| `GET` | `/api/denuncias/{id}` | JWT; denuncia dentro del ámbito del usuario |
| `GET` | `/api/denuncias/ticket/{ticket}` | JWT; detalle e historial dentro del ámbito del usuario |
| `POST` | `/api/denuncias` | JWT; registra denuncia |
| `PUT` | `/api/denuncias/{id}` | JWT de administración; actualiza estado, prioridad, departamento y resultado |
| `DELETE` | `/api/denuncias/{id}` | JWT de administración general; baja lógica con historial |
| `POST` | `/api/denuncias/{id}/duplicadas/{duplicadaId}` | JWT de administración general |
| `POST` | `/api/denuncias/{id}/evidencias` | JWT; adjunta JPG o PNG de hasta 10 MB |
| `GET` | `/api/denuncias/{id}/evidencias/{evidenciaId}` | JWT; descarga evidencia autorizada |
| `GET` | `/health` | Público; estado del proceso |
| `GET` | `/health/ready` | Público; comprueba conectividad a SQL Server |

Para obtener un token desde una herramienta API, envía `tipoCuenta` (`ciudadano` o `administrador`), `dui` y `password` a `POST /api/auth/token`, y luego usa `Authorization: Bearer <token>`. Los endpoints de la API responden errores con Problem Details y validan autorización por rol y propiedad/área.

## Verificación funcional

1. Confirma que `/health` y `/health/ready` devuelvan HTTP 200.
2. Abre `/swagger` y consulta los catálogos públicos.
3. Inicia sesión en la interfaz, crea una denuncia con ubicación, descripción y, opcionalmente, una imagen.
4. Verifica que el ticket aparezca en **Mis denuncias**, que el detalle muestre el historial y que la evidencia se pueda consultar.
5. Inicia sesión como administración, actualiza estado, prioridad y departamento; al finalizar, registra el resultado.
6. Vuelve al portal ciudadano y verifica que el estado y el historial reflejen los cambios.
7. Comprueba los filtros, el mapa y las estadísticas administrativas con los registros de la base, no con almacenamiento local del navegador.
8. Prueba que una petición REST sin Bearer sea rechazada y que una cuenta de área no pueda modificar denuncias de otra categoría.

## Publicar en IIS o Azure App Service

### IIS (destino de Persona 3)

1. Usa un servidor Windows con IIS y acceso administrativo. Instala el **.NET 10 Hosting Bundle** y reinicia IIS.
2. Instala o asigna una instancia SQL Server accesible desde el servidor IIS. No uses LocalDB bajo la identidad del Application Pool.
3. Crea una base vacía para producción y aplica las migraciones con una herramienta EF Core 10 compatible. Si se usa una base heredada, respáldala y valida primero el script de adopción; no lo ejecutes sobre una base con denuncias sin una migración de datos revisada.
4. Crea una carpeta persistente fuera de la carpeta publicada, por ejemplo `C:\DenunciasData\Evidencias`, y concede permiso **Modificar** a `IIS AppPool\SistemasDenuncias` (ajusta el nombre al Application Pool). La aplicación exige esta ubicación absoluta en producción y guarda allí las evidencias.
5. Configura estos valores en el entorno del servidor/IIS, con acceso restringido. No guardes secretos en el repositorio ni en el ZIP:

   | Variable | Propósito |
   |---|---|
   | `ASPNETCORE_ENVIRONMENT` | `Production` |
   | `ConnectionStrings__DefaultConnection` | SQL Server del ambiente; LocalDB no se permite en producción |
   | `Jwt__SigningKey` | Clave de firma JWT de al menos 32 bytes |
   | `SeedAdminGeneral__Dui` | DUI inicial del administrador general |
   | `SeedAdminGeneral__NombreCompleto` | Nombre inicial |
   | `SeedAdminGeneral__Password` | Contraseña inicial como secreto |
   | `EvidenceStorage__Directory` | Ruta absoluta persistente, por ejemplo `C:\DenunciasData\Evidencias` |

6. Publica desde la carpeta del proyecto y copia **el contenido** de `publish` a la carpeta del sitio IIS:

   ```powershell
   dotnet restore
   dotnet publish .\SistemasDenuncias.csproj -c Release -o .\publish
   ```

7. Crea un Application Pool dedicado, con **No Managed Code** y la identidad `ApplicationPoolIdentity`. Apunta el sitio a la carpeta publicada, configura un binding HTTPS con certificado válido y limita el acceso a la carpeta de evidencias. No habilites Swagger públicamente salvo que se proteja o se autorice expresamente.
8. Después del despliegue, sigue la lista de verificación de `Validacion_Final_Fase4.md`. Comprueba salud, conectividad SQL, autenticación, permisos, carga/descarga de evidencia y persistencia tras reiniciar el sitio.

Este repositorio no configura ni instala IIS o SQL Server automáticamente. El despliegue real requiere un servidor, permisos administrativos, SQL Server, certificado HTTPS y secretos provistos por el equipo. La grabación de evidencia o video de presentación debe realizarse en el entorno acordado por el equipo.
