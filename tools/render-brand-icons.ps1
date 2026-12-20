# Genera SVG/PNG/ICO de la familia LC / GAP / GAV / GAO / AIO y los copia a los repos.
# Requisito: Python 3 con Pillow (pip install pillow).
param(
  [switch]$CopyToRepos
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$py = Join-Path $PSScriptRoot "generate-brand-icons.py"
$args = @()
if ($CopyToRepos) { $args += "--copy-to-repos" }
python $py @args
if ($LASTEXITCODE -ne 0) { throw "generate-brand-icons.py fallo" }
Write-Host "Iconos en branding\icons. ImageMagick no es necesario."
