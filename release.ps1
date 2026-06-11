# Wib'SS yayin paketleri:
#  1) WibSS-v1.0-win-x64.zip      — tasinabilir TAM surum (hicbir kurulum gerektirmez)
#  2) WibSS-v1.0-win-x64-lite.zip — hafif surum (.NET 8 Desktop Runtime ister)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$proj = Join-Path $root "WibSS\WibSS.csproj"

Write-Host "[1/2] Tam surum derleniyor (self-contained)..."
dotnet publish $proj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o "$root\publish-full"
if ($LASTEXITCODE -ne 0) { Write-Host "DERLEME BASARISIZ!" -ForegroundColor Red; exit 1 }

Write-Host "[2/2] Hafif surum derleniyor (framework-dependent)..."
dotnet publish $proj -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o "$root\publish"
if ($LASTEXITCODE -ne 0) { Write-Host "DERLEME BASARISIZ!" -ForegroundColor Red; exit 1 }

Compress-Archive -Path "$root\publish-full\*" -DestinationPath "$root\WibSS-v1.0-win-x64.zip" -Force
Compress-Archive -Path "$root\publish\*" -DestinationPath "$root\WibSS-v1.0-win-x64-lite.zip" -Force

Write-Host ""
Write-Host "Hazir:"
Get-Item "$root\WibSS-v1.0-win-x64*.zip" | ForEach-Object {
    Write-Host ("  {0}  ({1:N1} MB)" -f $_.Name, ($_.Length / 1MB))
}
