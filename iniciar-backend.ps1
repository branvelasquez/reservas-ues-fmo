# ==========================================================
#  Inicia el backend (ASP.NET Core) del Sistema de Reservas
#  Uso (desde la carpeta reservas-ues-fmo):
#    powershell -ExecutionPolicy Bypass -File .\iniciar-backend.ps1
# ==========================================================
$ErrorActionPreference = 'Continue'
Set-Location $PSScriptRoot

Write-Host "1/4 Verificando Docker y PostgreSQL..." -ForegroundColor Cyan
docker inspect reservas_db *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host "No existe el contenedor reservas_db o Docker Desktop no esta abierto." -ForegroundColor Red
    Write-Host "Abra Docker Desktop. Si es la primera vez, ejecute: docker compose up -d" -ForegroundColor Yellow
    exit 1
}

# Solo inicia los contenedores si estan detenidos (no borra nada).
docker start reservas_db reservas_pgadmin *> $null

$intentos = 0
do {
    $estado = (docker inspect -f '{{.State.Health.Status}}' reservas_db).Trim()
    if ($estado -eq 'healthy') { break }
    Start-Sleep -Seconds 2
    $intentos++
} while ($intentos -lt 20)

if ($estado -ne 'healthy') {
    Write-Host "PostgreSQL no esta listo (estado: $estado). Revise: docker logs reservas_db --tail 30" -ForegroundColor Red
    exit 1
}
Write-Host "   PostgreSQL saludable." -ForegroundColor Green

Write-Host "2/4 Configurando clave JWT..." -ForegroundColor Cyan
# Se guarda en un archivo local (excluido de Git) para que las sesiones
# sigan siendo validas despues de reiniciar el backend.
$archivoClave = Join-Path $PSScriptRoot '.jwt-key.local'
if (-not (Test-Path $archivoClave)) {
    $nueva = [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
    [System.IO.File]::WriteAllText($archivoClave, $nueva)
}
$env:Jwt__Key = ([System.IO.File]::ReadAllText($archivoClave)).Trim()

Write-Host "3/4 Configurando conexion a PostgreSQL..." -ForegroundColor Cyan
$clave = (docker exec reservas_db printenv POSTGRES_PASSWORD).Trim()
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=reservas_ues;Username=reservas_admin;Password=$clave"
$env:ASPNETCORE_ENVIRONMENT = 'Development'

# Correo (SMTP) opcional: si existe .smtp.local (excluido de Git) se cargan
# sus variables. Sin ese archivo, los codigos se muestran en esta consola.
$archivoSmtp = Join-Path $PSScriptRoot '.smtp.local'
if (Test-Path $archivoSmtp) {
    foreach ($linea in [System.IO.File]::ReadAllLines($archivoSmtp)) {
        $texto = $linea.Trim()
        if ($texto -eq '' -or $texto.StartsWith('#') -or -not $texto.Contains('=')) { continue }
        $pos = $texto.IndexOf('=')
        $nombre = $texto.Substring(0, $pos).Trim()
        $valor = $texto.Substring($pos + 1).Trim()
        [System.Environment]::SetEnvironmentVariable($nombre, $valor, 'Process')
    }
    Write-Host "   Correo SMTP configurado ($env:Smtp__Host, $env:Smtp__User)." -ForegroundColor Green
} else {
    Write-Host "   Sin .smtp.local: los codigos de verificacion se mostraran en consola." -ForegroundColor Yellow
}

Write-Host "4/4 Compilando e iniciando la API en http://localhost:5092 ..." -ForegroundColor Cyan
Write-Host "   (Ctrl + C para detener. Los codigos de verificacion aparecen en esta consola.)" -ForegroundColor DarkGray
dotnet run --project .\backend\ReservasApi\ReservasApi.csproj --launch-profile http
