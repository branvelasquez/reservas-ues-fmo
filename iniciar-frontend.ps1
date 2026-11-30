# ==========================================================
#  Inicia el frontend (Angular) del Sistema de Reservas
#  Uso (desde la carpeta reservas-ues-fmo, en OTRA terminal):
#    powershell -ExecutionPolicy Bypass -File .\iniciar-frontend.ps1
# ==========================================================
$ErrorActionPreference = 'Continue'
Set-Location (Join-Path $PSScriptRoot 'frontend\reservas-web')

if (-not (Test-Path '.\node_modules')) {
    Write-Host "Instalando dependencias de Angular (solo la primera vez)..." -ForegroundColor Cyan
    npm install
    if ($LASTEXITCODE -ne 0) { Write-Host "Fallo npm install." -ForegroundColor Red; exit 1 }
}

Write-Host "Iniciando Angular en http://localhost:4200 ..." -ForegroundColor Cyan
npx ng serve --open
