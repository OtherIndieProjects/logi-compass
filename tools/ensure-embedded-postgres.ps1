# Prepara PostgreSQL embebido (empg) para el paquete Windows. Sin Docker.
# Requiere: dotnet tool install -g empg
param(
  [Parameter(Mandatory = $true)]
  [string]$Destination,

  [string]$Artifact = "",

  [string]$CopyFrom = "",

  [string]$ClusterName = "aaalogistics",

  [int]$Port = 5432
)

$ErrorActionPreference = "Stop"
$empg = Join-Path $env:USERPROFILE ".dotnet\tools\empg.exe"
if (-not (Test-Path $empg)) {
  throw "No se encuentra empg. Instale: dotnet tool install -g empg"
}

function Test-PgCtl([string]$path) {
  return (Test-Path (Join-Path $path "bin\pg_ctl.exe"))
}

function Stop-Cluster([string]$path) {
  & $empg -C $path stop -c $ClusterName -m Fast -w -t 60 2>$null | Out-Null
}

function Invoke-LabInit([int]$dbPort) {
  $dir = Join-Path ([IO.Path]::GetTempPath()) ("logi-pg-init-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Force -Path $dir | Out-Null
  try {
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Npgsql" Version="10.0.3" />
  </ItemGroup>
</Project>
"@ | Set-Content -Path (Join-Path $dir "Init.csproj") -Encoding UTF8

    @"
using Npgsql;

const int Port = $dbPort;
const string AppPassword = "aaa_dev_only_change_me";

await using (var conn = new NpgsqlConnection($"Host=127.0.0.1;Port={Port};Database=postgres;Username=postgres"))
{
    await conn.OpenAsync();
    await using (var roles = new NpgsqlCommand(
        """
        DO `$`$
        BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'aaa_owner') THEN
            CREATE ROLE aaa_owner NOLOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
          ELSE
            ALTER ROLE aaa_owner WITH NOLOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
          END IF;

          IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'aaa_app') THEN
            CREATE ROLE aaa_app LOGIN PASSWORD 'aaa_dev_only_change_me'
              NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
          ELSE
            ALTER ROLE aaa_app WITH LOGIN PASSWORD 'aaa_dev_only_change_me'
              NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
          END IF;
        END
        `$`$;
        """, conn))
    {
        await roles.ExecuteNonQueryAsync();
    }

    await using (var exists = new NpgsqlCommand(
        "SELECT 1 FROM pg_database WHERE datname = 'aaalogistics'", conn))
    {
        if (await exists.ExecuteScalarAsync() is null)
        {
            await using var create = new NpgsqlCommand("CREATE DATABASE aaalogistics", conn);
            await create.ExecuteNonQueryAsync();
        }
    }
}

await using (var conn = new NpgsqlConnection($"Host=127.0.0.1;Port={Port};Database=aaalogistics;Username=postgres"))
{
    await conn.OpenAsync();
    await using var grants = new NpgsqlCommand(
        """
        GRANT CONNECT ON DATABASE aaalogistics TO aaa_app;
        GRANT aaa_owner TO postgres;
        GRANT aaa_owner TO aaa_app;
        ALTER SCHEMA public OWNER TO aaa_owner;
        GRANT USAGE, CREATE ON SCHEMA public TO aaa_app;
        GRANT USAGE, CREATE ON SCHEMA public TO aaa_owner;
        ALTER DEFAULT PRIVILEGES FOR ROLE aaa_owner IN SCHEMA public
          GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO aaa_app;
        ALTER DEFAULT PRIVILEGES FOR ROLE aaa_owner IN SCHEMA public
          GRANT USAGE, SELECT, UPDATE ON SEQUENCES TO aaa_app;
        """, conn);
    await grants.ExecuteNonQueryAsync();
}

await using (var conn = new NpgsqlConnection(
    $"Host=127.0.0.1;Port={Port};Database=aaalogistics;Username=aaa_app;Password={AppPassword}"))
{
    await conn.OpenAsync();
    await using var who = new NpgsqlCommand(
        "SELECT pg_has_role(current_user, 'aaa_owner', 'MEMBER')", conn);
    var member = await who.ExecuteScalarAsync();
    if (member is not true)
    {
        throw new InvalidOperationException("aaa_app no es miembro de aaa_owner.");
    }
}

Console.WriteLine("LAB_PG_OK");
"@ | Set-Content -Path (Join-Path $dir "Program.cs") -Encoding UTF8

    Push-Location $dir
    try {
      & dotnet run -v q --nologo
      if ($LASTEXITCODE -ne 0) { throw "Init SQL de laboratorio fallo." }
    }
    finally {
      Pop-Location
    }
  }
  finally {
    Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue
  }
}

if (Test-Path $Destination) {
  Remove-Item -LiteralPath $Destination -Recurse -Force
}

$resolvedCopy = $CopyFrom
if ([string]::IsNullOrWhiteSpace($resolvedCopy)) {
  $candidate = Join-Path ([Environment]::GetFolderPath("Desktop")) "Gestion-All-In.One\postgres"
  if (Test-PgCtl $candidate) { $resolvedCopy = $candidate }
}

if (-not [string]::IsNullOrWhiteSpace($resolvedCopy) -and (Test-PgCtl $resolvedCopy)) {
  Write-Host "Copiando PostgreSQL desde $resolvedCopy"
  New-Item -ItemType Directory -Force -Path $Destination | Out-Null
  & robocopy $resolvedCopy $Destination /E /NFL /NDL /NJH /NJS /NC /NS | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "robocopy fallo al copiar Postgres (code $LASTEXITCODE)" }
  Stop-Cluster $Destination
  Write-Host "Postgres listo (copia): $Destination"
  exit 0
}

if ([string]::IsNullOrWhiteSpace($Artifact)) {
  $Artifact = Join-Path ([Environment]::GetFolderPath("Desktop")) `
    "LogisticSolution\Postgres\download\embedded-postgres-binaries-windows-amd64-17.11.0.jar"
}
if (-not (Test-Path $Artifact)) {
  throw "No hay copia local ni artifact de Postgres. Pase -CopyFrom o -Artifact."
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ("logi-pg-bin-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $stage | Out-Null
try {
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $zip = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path $Artifact).Path)
  $txz = Join-Path $stage "postgres.txz"
  try {
    $entry = $zip.Entries | Where-Object { $_.FullName -like "*.txz" } | Select-Object -First 1
    if (-not $entry) { throw "El artifact no contiene un .txz de Postgres." }
    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $txz, $true)
  }
  finally {
    $zip.Dispose()
  }

  $extract = Join-Path $stage "extract"
  New-Item -ItemType Directory -Force -Path $extract | Out-Null
  & tar -xf $txz -C $extract
  if (-not (Test-PgCtl $extract)) {
    throw "Tras extraer no aparece bin\pg_ctl.exe"
  }

  $parent = Split-Path -Parent $Destination
  if (-not [string]::IsNullOrWhiteSpace($parent)) {
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
  }
  Move-Item -LiteralPath $extract -Destination $Destination

  Write-Host "Adoptando instancia en $Destination"
  & $empg instance adopt $Destination `
    --name ("logi-pack-" + [guid]::NewGuid().ToString("N").Substring(0, 8)) `
    --port $Port `
    --listen 127.0.0.1 `
    --cluster $ClusterName `
    --locale C `
    --no-register
  if ($LASTEXITCODE -ne 0) { throw "empg instance adopt fallo" }

  & $empg -C $Destination start -c $ClusterName -w -t 90
  if ($LASTEXITCODE -ne 0) { throw "No arranco PostgreSQL embebido." }

  Invoke-LabInit -dbPort $Port

  Stop-Cluster $Destination
  Write-Host "Postgres listo (nuevo): $Destination"
}
finally {
  if (Test-Path $stage) {
    Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
  }
}
