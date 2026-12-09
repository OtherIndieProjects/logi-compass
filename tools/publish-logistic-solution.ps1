# Compatibilidad: el destino de publicación local es Desktop\LogiCompass.
# Use tools\publish-logi-compass.ps1.
param(
  [switch]$StopRunning
)

$ErrorActionPreference = "Stop"
Write-Warning "publish-logistic-solution.ps1 está renombrado a publish-logi-compass.ps1 (carpeta LogiCompass)."
& (Join-Path $PSScriptRoot "publish-logi-compass.ps1") -StopRunning:$StopRunning
