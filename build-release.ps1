# Wib'SS yayin derlemesi: tek dosyalik exe uretir.
# Cikti: publish\WibSS.exe
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

dotnet publish "$root\WibSS\WibSS.csproj" `
    -c Release `
    -r win-x64 `
    --self-contained false `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o "$root\publish"

if ($LASTEXITCODE -ne 0) {
    Write-Host ""
    Write-Host "DERLEME BASARISIZ! Yukaridaki hatalara bak." -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "Tamamlandi! Uygulama: $root\publish\WibSS.exe"
