# API REST de Denuncias — Alcaldía de Soyapango

Documentación de la API REST (Persona 1: Backend / API) del sistema de denuncias
ciudadanas. La API **reutiliza los mismos servicios de negocio** que las vistas MVC
(`IDenunciaService`), por lo que las reglas de autorización, las validaciones y el
registro de historial de estados son idénticos en ambos canales.

- **Autenticación:** JWT Bearer (esquema `ApiOrCookie`; las rutas `/api` usan JWT).
- **Formato:** JSON (`Content-Type: application/json`).
- **Errores:** siempre como `ProblemDetails` (`application/problem+json`).
- **Base URL en desarrollo:** `https://localhost:7100` (o `http://localhost:5100`).

---

## 1. Cómo ejecutar

```bash
# Compilar la solución
dotnet build SistemasDenuncias.slnx

# Ejecutar todas las pruebas (unitarias + integración de API)
dotnet test SistemasDenuncias.Tests/SistemasDenuncias.Tests.csproj

# Levantar la aplicación (perfil Development) para probar la API
dotnet run --project Denucias-sv/SistemasDenuncias.csproj
```

- **Swagger UI:** `https://localhost:7100/swagger` (solo en entorno `Development`).
  Usa el botón **Authorize** para pegar el token JWT obtenido en `POST /api/auth/login`
  (sin la palabra `Bearer`). El documento OpenAPI solo expone los endpoints `/api`.

---

## 2. Autenticación

El login devuelve un token JWT firmado (HMAC-SHA256). Envíelo en cada petición como
`Authorization: Bearer <token>`.

### `POST /api/auth/login`

**Request**

```json
{ "dui": "12345678-4", "password": "una-contrasena-valida" }
```

**Response 200**

```json
{ "token": "eyJhbGciOi...", "expira": "2026-12-02T23:00:00Z", "rol": "Ciudadano" }
```

Códigos: `200` OK · `400` datos inválidos · `401` credenciales incorrectas ·
`429` demasiados intentos (bloqueo temporal).

---

## 3. Tabla de endpoints

| Método | Ruta | Rol requerido | Request | Response | Códigos HTTP |
|--------|------|---------------|---------|----------|--------------|
| `GET` | `/api/denuncias` | Autenticado (Ciudadano / AdminArea / AdminGeneral) | Query: `estado`, `categoria`, `pagina`, `tamano` | `ListaDenunciasResponse` (paginada) | `200`, `401`, `403` |
| `GET` | `/api/denuncias/{id}` | Autenticado (con acceso a la denuncia) | — | `DenunciaResponse` | `200`, `401`, `404` |
| `POST` | `/api/denuncias` | Ciudadano | `CrearDenunciaRequest` | `DenunciaResponse` + cabecera `Location` | `201`, `400`, `401`, `403`, `422` |
| `PUT` | `/api/denuncias/{id}` | Autenticado (dueño ciudadano en estado inicial, o admin con permiso) | `ActualizarDenunciaRequest` | `DenunciaResponse` | `200`, `400`, `401`, `404`, `409`, `422` |
| `PATCH` | `/api/denuncias/{id}/estado` | Admin `PuedeGestionarCategoria` | `CambiarEstadoRequest` | `DenunciaResponse` | `200`, `400`, `401`, `403`, `404`, `422` |
| `DELETE` | `/api/denuncias/{id}` | `AdminGeneral` | — | (sin cuerpo) | `204`, `401`, `403`, `404` |
| `POST` | `/api/auth/login` | Anónimo | `{ "dui", "password" }` | `{ token, expira, rol }` | `200`, `400`, `401`, `429` |
| `GET` | `/api/auth/me` | Autenticado | — | `{ id, nombre, dui, categoria, roles }` | `200`, `401` |

### Reglas de visibilidad (alcance por rol)

- **Ciudadano:** solo ve/edita sus propias denuncias. Acceder a una ajena responde `404`.
- **AdminArea:** solo ve y gestiona las denuncias de **su** categoría.
- **AdminGeneral:** ve y gestiona todas las denuncias.

### Códigos de error (`ProblemDetails`)

| Código | Significado |
|--------|-------------|
| `400` | Datos inválidos (validación de `DataAnnotations` del DTO). |
| `401` | Falta el token Bearer o es inválido/expirado. |
| `403` | El usuario está autenticado pero no tiene rol/permiso suficiente. |
| `404` | El recurso no existe **o** el usuario no tiene acceso (no se filtra su existencia). |
| `409` | Conflicto de estado (p. ej. editar una denuncia que ya no está en estado inicial). |
| `422` | Los datos pasan las anotaciones pero incumplen las reglas de negocio. |

Ejemplo de error:

```json
{
  "type": "about:blank",
  "title": "Recurso no encontrado",
  "status": 404,
  "detail": "Recurso no encontrado.",
  "traceId": "0HN...",
  "correlationId": "0HN..."
}
```

---

## 4. Esquemas (DTOs)

### `CrearDenunciaRequest`

| Campo | Tipo | Obligatorio | Regla |
|-------|------|-------------|-------|
| `categoria` | string | Sí | Máx. 60. Debe existir en `CategoriasDenuncia.Todas`. |
| `descripcion` | string | Sí | Máx. 500. |
| `direccion` | string | Sí | Máx. 180. |
| `referencia` | string | No | Máx. 180. |
| `latitud` | decimal | No | Entre -90 y 90. |
| `longitud` | decimal | No | Entre -180 y 180. |
| `coordenadaAproximada` | bool | No | Por defecto `true`. |

Valores válidos de `categoria`: `Bacheo`, `Desechos sólidos`, `Chapoda y Áreas Verdes`,
`Obstrucción de vía`, `Luminaria dañada`, `Otro`.

### `ActualizarDenunciaRequest`

Igual que el anterior pero **sin** `categoria` (la categoría no se edita por API).

### `CambiarEstadoRequest`

| Campo | Tipo | Obligatorio | Regla |
|-------|------|-------------|-------|
| `estado` | string | Sí | Uno de `EstadosDenuncia.Todos`. |
| `prioridad` | string | No | `Común`, `Urgente` o `Súper urgente`. |
| `departamento` | string | No | Máx. 80. |
| `resultado` | string | No | Máx. 500. Obligatorio al pasar a `Finalizado`. |

Valores válidos de `estado`: `Recibido`, `En proceso`, `Enviado a Alcaldía`,
`Finalizado`, `Negada`, `Duplicada`.

### `DenunciaResponse` (detalle)

```json
{
  "id": 5,
  "ticket": "SOY-2026-00005",
  "categoria": "Bacheo",
  "descripcion": "Bache grande en la calle principal",
  "direccion": "Calle Principal #10",
  "referencia": "Frente al parque central",
  "latitud": 13.7,
  "longitud": -89.1,
  "coordenadaAproximada": true,
  "estado": "Recibido",
  "prioridad": "Común",
  "departamento": null,
  "resultado": null,
  "fechaCreacion": "2026-12-02T18:00:00Z",
  "fechaActualizacion": null,
  "historial": [
    { "estadoAnterior": "", "estadoNuevo": "Recibido", "mensaje": null, "fechaCambio": "2026-12-02T18:00:00Z" }
  ]
}
```

### `ListaDenunciasResponse` (lista paginada)

```json
{
  "items": [
    {
      "id": 5,
      "ticket": "SOY-2026-00005",
      "categoria": "Bacheo",
      "estado": "Recibido",
      "prioridad": "Común",
      "direccion": "Calle Principal #10",
      "fechaCreacion": "2026-12-02T18:00:00Z"
    }
  ],
  "pagina": 1,
  "tamano": 10,
  "total": 1
}
```

---

## 5. Ejemplos con `curl`

### Ejemplo 1 — Iniciar sesión y obtener el token

```bash
curl -X POST "https://localhost:7100/api/auth/login" \
  -H "Content-Type: application/json" \
  -k \
  -d '{"dui":"12345678-4","password":"una-contrasena-valida"}'
```

### Ejemplo 2 — Crear una denuncia (rol Ciudadano)

```bash
TOKEN="eyJhbGciOi..."

curl -X POST "https://localhost:7100/api/denuncias" \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" \
  -k \
  -d '{
        "categoria": "Bacheo",
        "descripcion": "Bache grande en la calle principal",
        "direccion": "Calle Principal #10",
        "referencia": "Frente al parque central",
        "latitud": 13.7,
        "longitud": -89.1,
        "coordenadaAproximada": true
      }'
```

Respuesta `201 Created` con cabecera `Location: /api/denuncias/{id}` y el recurso creado.

### Ejemplo 3 — Cambiar el estado de una denuncia (rol AdminArea / AdminGeneral)

```bash
TOKEN="eyJ...token-de-administrador..."

curl -X PATCH "https://localhost:7100/api/denuncias/5/estado" \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" \
  -k \
  -d '{
        "estado": "En proceso",
        "prioridad": "Urgente",
        "departamento": "Obras Públicas"
      }'
```

Respuesta `200 OK` con la denuncia actualizada; el servicio registra el cambio de estado
en el historial y genera la notificación correspondiente.

---

## 6. Pruebas de la API

Las pruebas de integración HTTP viven en `SistemasDenuncias.Tests`:

- `CustomWebApplicationFactory.cs`: reemplaza SQL Server por SQLite en memoria y
  configura `JwtSettings` y las contraseñas semilla para las pruebas.
- `DenunciasApiTests.cs`: verifica código y cuerpo (401 sin token, 201 + `Location`,
  400/422 con `ProblemDetails`, 404 entre ciudadanos, 403 en `PATCH`/`DELETE`,
  alcance por rol, consistencia de `PUT`/`GET`, historial en `PATCH`, `DELETE` → 204 → 404).
- `ApiFuncionalTests.cs`: flujo completo login → crear → consultar → admin cambia estado →
  ciudadano ve el nuevo estado → admin elimina.

```bash
dotnet test SistemasDenuncias.Tests/SistemasDenuncias.Tests.csproj
```
