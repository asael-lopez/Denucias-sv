<#
.SYNOPSIS
    Script de despliegue del Sistema de Denuncias en IIS (Windows).

.DESCRIPTION
    Automatiza los pasos de publicación y despliegue:
      1. Verifica requisitos (.NET SDK, dotnet ef, sitio IIS).
      2. Publica la aplicación en modo Release con el perfil FolderProfile.
      3. Copia los archivos publicados a la carpeta del sitio en IIS.
      4. Detiene el Application Pool, copia archivos y lo reinicia.
      5. Ejecuta el Health Check para validar que la app responde.

.PARAMETER SitioIIS
    Nombre del sitio en IIS (default: "SistemasDenuncias").

.PARAMETER AppPool
    Nombre del Application Pool en IIS (default: "SistemasDenuncias").

.PARAMETER DestinoCopia
    Ruta física del sitio en el servidor IIS (default: "C:\inetpub\wwwroot\denuncias").

.PARAMETER UrlBase
    URL base del sitio para validar el Health Check (default: "http://localhost").

.EXAMPLE
    .\deploy.ps1
    .\deploy.ps1 -SitioIIS "Denuncias" -AppPool "Denuncias" -DestinoCopia "D:\sitios\denuncias" -UrlBase "https://denuncias.soyapango.gob.sv"
#>
param(
    [string]$SitioIIS    = "SistemasDenuncias",
    [string]$AppPool     = "SistemasDenuncias",
    [string]$DestinoCopia = "C:\inetpub\wwwroot\denuncias",
    [string]$UrlBase     = "http://localhost"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# ── Colores ────────────────────────────────────────────────────────────────────
function OK   { param($msg) Write-Host "  [OK] $msg" -ForegroundColor Green  }
function INFO { param($msg) Write-Host "  [··] $msg" -ForegroundColor Cyan   }
function WARN { param($msg) Write-Host "  [!] $msg"  -ForegroundColor Yellow }
function FAIL { param($msg) Write-Host "  [✗] $msg"  -ForegroundColor Red; exit 1 }

$csproj   = Join-Path $PSScriptRoot "Denucias-sv\SistemasDenuncias.csproj"
$publicar = Join-Path $PSScriptRoot "Denucias-sv\bin\Release\net10.0\publish"

Write-Host ""
Write-Host "════════════════════════════════════════════════════" -ForegroundColor Magenta
Write-Host "   Sistema de Denuncias — Despliegue en IIS" -ForegroundColor Magenta
Write-Host "════════════════════════════════════════════════════" -ForegroundColor Magenta
Write-Host ""

# ── 1. Requisitos ──────────────────────────────────────────────────────────────
INFO "Verificando requisitos…"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    FAIL ".NET SDK no encontrado. Instala el ASP.NET Core Hosting Bundle 10 desde https://dotnet.microsoft.com/download/dotnet/10.0"
}
$sdkVer = (dotnet --version 2>&1)
OK ".NET SDK: $sdkVer"

if (-not (Test-Path $csproj)) {
    FAIL "No se encontró el archivo de proyecto: $csproj"
}
OK "Proyecto encontrado: $csproj"

# WebAdministration solo está disponible en IIS (Windows Server / IIS instalado)
$iisDisponible = $false
try {
    Import-Module WebAdministration -ErrorAction Stop
    $iisDisponible = $true
    OK "Módulo WebAdministration cargado."
} catch {
    WARN "Módulo WebAdministration no disponible. Se omitirán los pasos de IIS (AppPool stop/start)."
}

# ── 2. Publicar ────────────────────────────────────────────────────────────────
INFO "Publicando con perfil FolderProfile (Release)…"
dotnet publish $csproj `
    --configuration Release `
    -p:PublishProfile=FolderProfile `
    --nologo

if ($LASTEXITCODE -ne 0) { FAIL "dotnet publish falló (código $LASTEXITCODE)." }
OK "Publicación completada en: $publicar"

# ── 3. Detener Application Pool ────────────────────────────────────────────────
if ($iisDisponible) {
    INFO "Deteniendo Application Pool '$AppPool'…"
    try {
        Stop-WebAppPool -Name $AppPool -ErrorAction Stop
        # Esperar hasta que el pool se detenga completamente (máx. 10 s)
        $intentos = 0
        while ((Get-WebAppPoolState -Name $AppPool).Value -ne "Stopped" -and $intentos -lt 10) {
            Start-Sleep -Seconds 1
            $intentos++
        }
        OK "Application Pool detenido."
    } catch {
        WARN "No se pudo detener el AppPool '$AppPool': $_"
    }
}

# ── 4. Copiar archivos ─────────────────────────────────────────────────────────
INFO "Copiando archivos a '$DestinoCopia'…"

if (-not (Test-Path $DestinoCopia)) {
    New-Item -ItemType Directory -Path $DestinoCopia -Force | Out-Null
    OK "Carpeta destino creada."
}

# Copiar recursivamente, sobreescribiendo
Copy-Item -Path "$publicar\*" -Destination $DestinoCopia -Recurse -Force
OK "Archivos copiados correctamente."

# ── 5. Reiniciar Application Pool ─────────────────────────────────────────────
if ($iisDisponible) {
    INFO "Iniciando Application Pool '$AppPool'…"
    try {
        Start-WebAppPool -Name $AppPool -ErrorAction Stop
        OK "Application Pool iniciado."
    } catch {
        WARN "No se pudo iniciar el AppPool '$AppPool': $_"
    }
}

# ── 6. Validar Health Check ────────────────────────────────────────────────────
INFO "Validando Health Check en $UrlBase/health …"
$ok = $false
for ($i = 1; $i -le 6; $i++) {
    Start-Sleep -Seconds 5
    try {
        $resp = Invoke-WebRequest -Uri "$UrlBase/health" -UseBasicParsing -TimeoutSec 10
        if ($resp.StatusCode -eq 200) {
            OK "Health Check respondió HTTP 200. La aplicación está en línea."
            $ok = $true
            break
        }
    } catch {
        WARN "Intento $i/6 — La app aún no responde. Esperando…"
    }
}

if (-not $ok) {
    FAIL "El Health Check no respondió tras 30 s. Revisa los logs en '$DestinoCopia\logs\' y el Visor de Eventos de Windows."
}

# ── 7. Resumen ─────────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host "   Despliegue completado exitosamente." -ForegroundColor Green
Write-Host "   URL: $UrlBase" -ForegroundColor Green
Write-Host "   Logs: $DestinoCopia\logs\" -ForegroundColor Green
Write-Host "════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host ""

Write-Host "PRÓXIMOS PASOS si es el primer despliegue:" -ForegroundColor Yellow
Write-Host "  1. Editar web.config en '$DestinoCopia' con la conexión SQL y el JwtSettings:SecretKey reales." -ForegroundColor Yellow
Write-Host "  2. Verificar que el Application Pool use 'Sin código administrado' (.NET CLR = None)." -ForegroundColor Yellow
Write-Host "  3. Dar permisos de escritura al usuario del AppPool sobre '$DestinoCopia\logs\'." -ForegroundColor Yellow
Write-Host ""
