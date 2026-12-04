# Validación final de Fase 4

Este documento separa las verificaciones locales ya ejecutadas de las que requieren el servidor IIS de producción. No constituye evidencia de un despliegue público.

## Resultados locales

| Comprobación | Resultado |
|---|---|
| Compilación Release | Aprobada, 0 errores y 0 advertencias |
| Pruebas automatizadas actuales | Aprobadas: 7 de 7 |
| `GET /health` | HTTP 200 |
| `GET /health/ready` | HTTP 200; SQL Server accesible desde la aplicación local |
| `GET /swagger/v1/swagger.json` | HTTP 200 |
| `GET /api/catalogos/opciones` | HTTP 200 |
| `GET /api/denuncias` sin Bearer | HTTP 401, como corresponde |
| Interfaz ciudadana y evidencia | El usuario confirmó que una imagen JPG/PNG válida se cargó correctamente |

Las pruebas unitarias cubren validación de coordenadas, prioridad asignada por ciudadanos, creación/actualización e historial, rechazo de finalización sin resultado, baja lógica con auditoría, autorreferencia de duplicados y emisión/validación de JWT. No sustituyen pruebas de integración exhaustivas para todos los endpoints y roles.

## Lista de aceptación que debe ejecutarse en IIS

Registrar resultado, fecha y evidencia sin incluir credenciales, tokens ni datos personales reales.

| Escenario | Resultado esperado | Estado |
|---|---|---|
| `/health` y `/health/ready` | HTTP 200 y conexión a la base de producción | Pendiente del despliegue IIS |
| API de denuncias sin token | HTTP 401 | Verificado localmente |
| Inicio de sesión ciudadano y administrador | Acceso según rol | Pendiente de repetir en IIS |
| Crear y consultar una denuncia | Ticket, datos e historial persistidos | Pendiente de repetir en IIS |
| Actualizar estado, prioridad y departamento | Cambio visible y auditado | Pendiente de repetir en IIS |
| Adjuntar y consultar evidencia JPG/PNG válida | Archivo accesible solo con autorización y persistente tras reinicio | Pendiente de repetir en IIS |
| Archivo no permitido o mayor a 10 MB | Rechazo visible, sin guardar evidencia inválida | Validación en cliente y servidor; falta prueba integrada |
| Admin de área fuera de su categoría | Acceso denegado | Pendiente de prueba integrada |
| Reiniciar el Application Pool | Los datos y las evidencias siguen disponibles | Pendiente del despliegue IIS |

## Propuesta de mejoras

1. Ampliar las pruebas automatizadas con pruebas de integración para autenticación, autorización por área, respuestas HTTP, CRUD e ingreso de evidencias.
2. Agregar notificaciones por correo cuando cambie el estado de una denuncia, usando un proveedor configurado mediante secretos.
3. Incorporar alertas y monitoreo de errores y disponibilidad en producción, además del registro local de solicitudes.
4. Mejorar la accesibilidad y realizar pruebas de usabilidad con ciudadanos y personal municipal.

## Estado del despliegue

La aplicación todavía no está publicada en IIS. En la computadora de desarrollo no se detectó el servicio IIS ni una instancia de SQL Server; se utilizó SQL Server LocalDB. Para completar esta sección se necesita un servidor Windows con IIS, SQL Server accesible, permisos administrativos, ruta persistente para evidencias y certificado HTTPS. Consultar `Guia_Despliegue_Fase4.md` antes de publicar.
