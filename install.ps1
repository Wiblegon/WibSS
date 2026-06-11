# Wib'SS tek komut kurulum betigi
# Kullanim:  irm https://raw.githubusercontent.com/KULLANICI/WibSS/main/install.ps1 | iex
$ErrorActionPreference = "Stop"

$repo = "KULLANICI/WibSS"   # GitHub deposu (kullanici-adi/depo)
$dest = Join-Path $env:LOCALAPPDATA "Programs\WibSS"

Write-Host "Wib'SS indiriliyor..." -ForegroundColor Cyan
$release = Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest"
$asset = $release.assets | Where-Object { $_.name -like "WibSS-*-win-x64.zip" -and $_.name -notlike "*lite*" } | Select-Object -First 1
if (-not $asset) { Write-Host "Indirme dosyasi bulunamadi!" -ForegroundColor Red; exit 1 }

$zip = Join-Path $env:TEMP $asset.name
Invoke-WebRequest $asset.browser_download_url -OutFile $zip

Write-Host "Kuruluyor: $dest"
Get-Process WibSS -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500
New-Item -ItemType Directory -Force $dest | Out-Null
Expand-Archive -Path $zip -DestinationPath $dest -Force
Remove-Item $zip -Force

# Baslat menusu kisayolu
$shortcut = Join-Path ([Environment]::GetFolderPath("Programs")) "Wib'SS.lnk"
$ws = New-Object -ComObject WScript.Shell
$lnk = $ws.CreateShortcut($shortcut)
$lnk.TargetPath = Join-Path $dest "WibSS.exe"
$lnk.Save()

Start-Process (Join-Path $dest "WibSS.exe")
Write-Host "Wib'SS kuruldu ve baslatildi! ($($release.tag_name))" -ForegroundColor Green
