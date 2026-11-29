# Empaqueta LogisticSolution-Windows-x64.zip para GitHub Releases (modo prueba).
# Incluye credenciales de laboratorio documentadas (no son secretos de producción).
# No incluye Postgres data local, keys JWT/PII de un PC concreto, ni carpeta tools de lab.
param(
  [string]$OutputZip = ""
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Split-Path -Parent $PSScriptRoot)).Path
$staging = Join-Path ([Environment]::GetFolderPath("Desktop")) "_logi-compass-release-staging"
$inner = Join-Path $staging "LogisticSolution"

if ([string]::IsNullOrWhiteSpace($OutputZip)) {
  $OutputZip = Join-Path $root "download\LogisticSolution-Windows-x64.zip"
}

Write-Host "Staging: $staging"
if (Test-Path $staging) { Remove-Item -Recurse -Force $staging }
New-Item -ItemType Directory -Force -Path $inner | Out-Null

$projects = @(
  @{ Project = "src\AAALogistics.Client\AAALogistics.Client.csproj"; Output = "Cliente" },
  @{ Project = "src\AAALogistics.Host\AAALogistics.Host.csproj"; Output = "Servidor" },
  @{ Project = "src\AAALogistics.Portal\AAALogistics.Portal.csproj"; Output = "Portal" }
)
foreach ($item in $projects) {
  $out = Join-Path $inner $item.Output
  New-Item -ItemType Directory -Force -Path $out | Out-Null
  dotnet publish (Join-Path $root $item.Project) -c Release -o $out
  if ($LASTEXITCODE -ne 0) { throw "dotnet publish falló: $($item.Project)" }
}

# Quitar PDBs grandes y Data/keys generados en este PC (el Host crea keys nuevas al arrancar).
Get-ChildItem -Path $inner -Recurse -Include *.pdb -File | Remove-Item -Force
$servidorData = Join-Path $inner "Servidor\Data"
if (Test-Path $servidorData) { Remove-Item -Recurse -Force $servidorData }

$docs = Join-Path $inner "docs"
New-Item -ItemType Directory -Force -Path $docs | Out-Null
foreach ($pdf in @("Guia-Logi-Compass.pdf", "Guia-API-Logi-Compass.pdf")) {
  $src = Join-Path $root "docs\$pdf"
  if (Test-Path $src) { Copy-Item $src (Join-Path $docs $pdf) -Force }
}

$leeme = @"
AAA Logistics Studio — LogisticSolution
=======================================
Logi Compass = brújula logística dentro del Studio.

USO (modo prueba)
1) PostgreSQL en 127.0.0.1:5432, base aaalogistics,
   usuario aaa_app / password aaa_dev_only_change_me
   (desde el repo: deploy/.env.example + docker compose)
2) Iniciar Servidor.bat
3) Iniciar Cliente.bat
4) Guía usuario: docs\Guia-Logi-Compass.pdf
5) Guía API: docs\Guia-API-Logi-Compass.pdf
   OpenAPI/Scalar: http://127.0.0.1:5088/scalar

Credenciales de laboratorio (cámbielas después)
  Usuario:  admin
  Password: AdminLocalDev2026!

El primer arranque crea ese administrador solo.
Estas claves son de prueba pública, no de producción.

APIs: 5088 interno / 5089 portal (solo 127.0.0.1)
"@
Set-Content -Path (Join-Path $inner "LEEME.txt") -Value $leeme -Encoding UTF8

$batServer = @"
@echo off
rem Modo prueba: Development carga appsettings.Development.json (lab).
set ASPNETCORE_ENVIRONMENT=Development
cd /d "%~dp0Servidor"
AAALogistics.Server.exe
pause
"@
$batClient = @"
@echo off
cd /d "%~dp0Cliente"
start AAALogistics.Client.exe
"@
Set-Content -Path (Join-Path $inner "Iniciar Servidor.bat") -Value $batServer -Encoding ASCII
Set-Content -Path (Join-Path $inner "Iniciar Cliente.bat") -Value $batClient -Encoding ASCII

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $OutputZip) | Out-Null
if (Test-Path $OutputZip) { Remove-Item -Force $OutputZip }
Compress-Archive -Path $inner -DestinationPath $OutputZip -CompressionLevel Optimal
Write-Host "ZIP: $OutputZip"
Get-Item $OutputZip | Format-List FullName, Length, LastWriteTime

Remove-Item -Recurse -Force $staging
Write-Host "Staging eliminado."
