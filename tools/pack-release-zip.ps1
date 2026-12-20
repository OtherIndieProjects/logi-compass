# Empaqueta LogiCompass-Windows-x64.zip para GitHub Releases (modo prueba).
# Incluye PostgreSQL embebido (sin Docker) y credenciales de laboratorio documentadas.
# No incluye keys JWT/PII de un PC concreto ni carpeta tools de lab.
param(
  [string]$OutputZip = "",
  [string]$PostgresSource = "",
  [string]$PostgresArtifact = "",
  [switch]$SkipPostgres
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Split-Path -Parent $PSScriptRoot)).Path
$staging = Join-Path ([Environment]::GetFolderPath("Desktop")) "_logi-compass-release-staging"
$inner = Join-Path $staging "LogiCompass"

if ([string]::IsNullOrWhiteSpace($OutputZip)) {
  $OutputZip = Join-Path $root "download\LogiCompass-Windows-x64.zip"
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
  dotnet publish (Join-Path $root $item.Project) -c Release -o $out -p:NuGetAudit=false --nologo
  if ($LASTEXITCODE -ne 0) { throw "dotnet publish falló: $($item.Project)" }
}

# Quitar PDBs grandes y Data/keys generados en este PC (el Host crea keys nuevas al arrancar).
Get-ChildItem -Path $inner -Recurse -Include *.pdb -File | Remove-Item -Force
$servidorData = Join-Path $inner "Servidor\Data"
if (Test-Path $servidorData) { Remove-Item -Recurse -Force $servidorData }

$prodExample = Join-Path $root "src\AAALogistics.Host\appsettings.Production.json.example"
$servidorDir = Join-Path $inner "Servidor"
if (Test-Path $prodExample) {
  Copy-Item $prodExample (Join-Path $servidorDir "appsettings.Production.json.example") -Force
}

# Quitar runtimes que no son Windows (el paquete es PC Windows).
Get-ChildItem -Path $inner -Recurse -Directory -Filter "runtimes" | ForEach-Object {
  Get-ChildItem $_.FullName -Directory | Where-Object { $_.Name -notlike "win*" } | Remove-Item -Recurse -Force
}

if (-not $SkipPostgres) {
  $pgOut = Join-Path $inner "postgres"
  $ensure = Join-Path $PSScriptRoot "ensure-embedded-postgres.ps1"
  $ensureArgs = @{ Destination = $pgOut }
  if (-not [string]::IsNullOrWhiteSpace($PostgresSource)) { $ensureArgs.CopyFrom = $PostgresSource }
  if (-not [string]::IsNullOrWhiteSpace($PostgresArtifact)) { $ensureArgs.Artifact = $PostgresArtifact }
  & $ensure @ensureArgs
  if ($LASTEXITCODE -ne 0) { throw "ensure-embedded-postgres fallo" }
}

$docs = Join-Path $inner "docs"
New-Item -ItemType Directory -Force -Path $docs | Out-Null
foreach ($pdf in @("Guia-Logi-Compass.pdf", "Guia-API-Logi-Compass.pdf")) {
  $src = Join-Path $root "docs\$pdf"
  if (Test-Path $src) { Copy-Item $src (Join-Path $docs $pdf) -Force }
}

$leeme = @"
LogiCompass
===========
Paquete Windows listo para usar (misma solucion, compilada).
No necesita Docker. PostgreSQL va dentro de esta carpeta.

USO (modo prueba)
1) Iniciar Servidor.bat
   Primero arranca PostgreSQL embebido y espera a que acepte conexiones.
   Despues abre el servidor LogiCompass.
2) Iniciar Cliente.bat
3) Guia usuario: docs\Guia-Logi-Compass.pdf
4) Guia API: docs\Guia-API-Logi-Compass.pdf
   OpenAPI/Scalar: http://127.0.0.1:5088/scalar

Requisitos
  .NET 10 Runtime
  empg:  dotnet tool install -g empg

Credenciales de laboratorio (cambielas despues)
  Usuario:  admin
  Password: AdminLocalDev2026!

El primer arranque crea ese administrador solo.
Estas claves son de prueba publica, no de produccion.

SAP
  Viene apagado. Edite Servidor\appsettings.json, seccion Sap
  (Enabled, BaseUrl, usuario o token) y reinicie el servidor.
  En el cliente: Sistema -> Integraciones SAP

APIs: 5088 interno / 5089 portal (solo 127.0.0.1)
Si el puerto 5432 esta ocupado, cierre el otro PostgreSQL y vuelva a abrir el servidor.
"@
Set-Content -Path (Join-Path $inner "LEEME.txt") -Value $leeme -Encoding UTF8

$batServer = @"
@echo off
setlocal
cd /d "%~dp0"
title Servidor LogiCompass
set "EMPG=%USERPROFILE%\.dotnet\tools\empg.exe"
set "PG=%~dp0postgres"

if not exist "%EMPG%" (
  echo No se encuentra empg en %USERPROFILE%\.dotnet\tools\empg.exe
  echo Instale:  dotnet tool install -g empg
  echo Este paquete arranca PostgreSQL en local. No usa Docker.
  pause
  exit /b 1
)

if not exist "%PG%\bin\pg_ctl.exe" (
  echo No esta PostgreSQL dentro de esta carpeta (postgres\).
  pause
  exit /b 1
)

echo [1/2] Arrancando PostgreSQL...
"%EMPG%" -C "%PG%" start -c aaalogistics -w -t 90
if errorlevel 1 (
  echo.
  echo PostgreSQL no acepta conexiones en 127.0.0.1:5432.
  echo Si ese puerto ya lo usa otro programa, cierralo y vuelve a abrir este acceso.
  echo No se inicia LogiCompass.
  pause
  exit /b 1
)

echo PostgreSQL acepta conexiones.
echo [2/2] Arrancando LogiCompass...

powershell -NoProfile -Command "try { `$c = New-Object System.Net.Sockets.TcpClient; `$c.Connect('127.0.0.1',5088); `$c.Close(); exit 0 } catch { exit 1 }"
if not errorlevel 1 (
  echo El servidor Logi ya esta en marcha en http://127.0.0.1:5088
  echo Puede abrir Iniciar Cliente.bat
  pause
  exit /b 0
)

rem Modo prueba: Development carga appsettings.Development.json (lab).
set ASPNETCORE_ENVIRONMENT=Development
cd /d "%~dp0Servidor"
LogiCompass.Server.exe
echo.
echo El servidor se ha cerrado.
pause
"@
$batClient = @"
@echo off
cd /d "%~dp0Cliente"
start LogiCompass.Client.exe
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
