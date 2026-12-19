# Compila la APK firmada de Logi Compass Mobile en dist/android.
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\AAALogistics.Mobile\AAALogistics.Mobile.csproj"
$outDir = Join-Path $root "dist\android"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
dotnet publish $project -f net9.0-android -c Release -r android-arm64 -p:AndroidPackageFormat=apk --nologo
if ($LASTEXITCODE -ne 0) { throw "publish mobile fallo" }
$buildDir = Join-Path $root "src\AAALogistics.Mobile\bin\Release\net9.0-android"
Get-ChildItem $buildDir -Recurse -Filter "*-Signed.apk" | ForEach-Object {
    Copy-Item $_.FullName (Join-Path $outDir "com.logicompass-Signed.apk") -Force
    Write-Host "APK $($_.Name)"
}
Get-ChildItem $buildDir -Recurse -Filter "*.apk" | Where-Object { $_.Name -notlike '*Signed*' } | ForEach-Object {
    Copy-Item $_.FullName (Join-Path $outDir "com.logicompass.apk") -Force
}
Write-Host "Listo en $outDir"