# Publica el árbol de producto a github/main como un único commit orphan.
# NO borra markdown ni memoria de estudio del working tree del PC.
# Exclusiones solo en el commit que se fuerza a GitHub.
param(
  [Parameter(Mandatory = $true)]
  [string]$Version,

  [string]$Message = "",

  [switch]$SkipPush,

  [switch]$KeepWorktree
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Split-Path -Parent $PSScriptRoot)).Path
Set-Location $root

if ($Version -notmatch '^\d+\.\d+\.\d+') {
  throw "Version debe ser semver x.y.z (recibido: $Version)."
}

if ([string]::IsNullOrWhiteSpace($Message)) {
  $Message = "Release $Version"
}

$branch = git rev-parse --abbrev-ref HEAD
if ($LASTEXITCODE -ne 0) { throw "No es un repo git." }
# Solo cambios trackeados: ficheros untracked locales (spikes WIP, etc.) no bloquean.
$status = git status --porcelain --untracked-files=no
if ($status) {
  throw "Working tree sucio (tracked). Commit o stash antes de publicar.`n$status"
}

$workParent = Join-Path ([Environment]::GetFolderPath("Desktop")) "_logi-compass-github-publish"
$worktree = Join-Path $workParent "tree"
if (Test-Path $workParent) {
  Remove-Item -Recurse -Force $workParent
}
New-Item -ItemType Directory -Force -Path $workParent | Out-Null

Write-Host "Worktree temporal: $worktree"
git worktree add --detach $worktree HEAD
if ($LASTEXITCODE -ne 0) { throw "git worktree add falló." }

try {
  Push-Location $worktree

  # Orphan: mismo árbol, historial nuevo.
  git checkout --orphan "publish-$Version"
  if ($LASTEXITCODE -ne 0) { throw "checkout --orphan falló." }

  # Rutas de estudio / Cursor / IA / lab — fuera de GitHub; siguen en el PC.
  $exclude = @(
    "docs/adr",
    "docs/es/spikes",
    "docs/threat-model",
    "docs/es/threat-model-c.md",
    "docs/es/guias/_plantilla.md",
    "tools/spikes",
    "spikes"
  )

  foreach ($path in $exclude) {
    if (Test-Path $path) {
      # -f: en orphan el índice ya tiene staged el árbol completo.
      git rm -rf --ignore-unmatch --quiet -- $path 2>$null
      if (Test-Path $path) {
        Remove-Item -Recurse -Force $path
      }
      Write-Host "Excluido de GitHub: $path"
    }
  }

  # Defensa: nada de Cursor ni datos locales por si alguien los trackeó.
  foreach ($path in @(".cursor", "download/*.zip", "deploy/.env")) {
    git rm -r --ignore-unmatch --quiet -- $path 2>$null
  }

  git add -A
  $env:GIT_AUTHOR_DATE = (Get-Date).ToString("yyyy-MM-ddTHH:mm:ssK")
  $env:GIT_COMMITTER_DATE = $env:GIT_AUTHOR_DATE
  git -c user.useConfigOnly=true commit -m $Message
  if ($LASTEXITCODE -ne 0) { throw "commit orphan falló." }

  $sha = git rev-parse HEAD
  Write-Host "Orphan commit: $sha ($Message)"

  # Comprobar que exclusiones no están en el árbol público.
  $bad = @()
  foreach ($path in @("docs/adr", "docs/es/spikes", "tools/spikes", "docs/threat-model", "docs/es/threat-model-c.md", ".cursor")) {
    $listed = git ls-tree -r --name-only HEAD -- $path
    if ($listed) { $bad += $path }
  }
  if ($bad.Count -gt 0) {
    throw "El commit orphan aún contiene rutas prohibidas: $($bad -join ', ')"
  }

  if (-not $SkipPush) {
    git push --force github "HEAD:main"
    if ($LASTEXITCODE -ne 0) { throw "push --force github HEAD:main falló." }

    $tag = "v$Version"
    git tag -f $tag HEAD
    git push --force github "refs/tags/$tag"
    if ($LASTEXITCODE -ne 0) { throw "push tag $tag falló." }
    Write-Host "Publicado github/main + $tag"
  }
  else {
    Write-Host "SkipPush: commit local en worktree listo ($sha)."
  }
}
finally {
  Pop-Location
  Set-Location $root
  git worktree remove --force $worktree 2>$null
  if (-not $KeepWorktree -and (Test-Path $workParent)) {
    Remove-Item -Recurse -Force $workParent -ErrorAction SilentlyContinue
  }
}

# Verificar que el PC sigue con las MD internas.
$mustExist = @(
  "docs/adr/0001-monolito-modular.md",
  "docs/es/spikes/README.md",
  "docs/es/threat-model-c.md",
  "tools/spikes/s1-avalonia-grid/README.md"
)
foreach ($path in $mustExist) {
  $full = Join-Path $root $path
  if (-not (Test-Path $full)) {
    throw "Regresión: faltó MD local tras publish: $path"
  }
}

Write-Host "OK. Rama de trabajo intacta: $branch"
Write-Host "MD internas del PC verificadas (no borradas)."
