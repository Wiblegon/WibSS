# Dil dosyalarini toplu gunceller:
# 1) Kucuk klavye kisayol adlari: Shift+H -> Alt+H ailesi
# 2) "st_surprise" anahtarini ekler (surprise.json'dan okur)
$ErrorActionPreference = "Stop"
$langDir = Join-Path $PSScriptRoot "..\WibSS\Lang"
$sur = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot "surprise.json")) | ConvertFrom-Json
$utf8 = New-Object System.Text.UTF8Encoding($false)

foreach ($f in Get-ChildItem $langDir -Filter *.json) {
    $code = $f.BaseName
    $c = [System.IO.File]::ReadAllText($f.FullName)

    # Sirali degisim: once Alt+Shift+H'yi koru, sonra Shift+H -> Alt+H
    $c = $c.Replace("Alt+Shift+H", "%%TMP%%")
    $c = $c.Replace("Shift+H", "Alt+H")
    $c = $c.Replace("%%TMP%%", "Shift+Alt+H")
    # Fransizca varyanti (Maj = Shift)
    $c = $c.Replace("Alt+Maj+H", "%%TMP%%")
    $c = $c.Replace("Maj+H", "Alt+H")
    $c = $c.Replace("%%TMP%%", "Maj+Alt+H")

    if ($c -notmatch '"st_surprise"') {
        $val = $sur.$code
        if (-not $val) { $val = $sur.en }
        $ins = '"st_surprise": "' + $val + '",' + "`r`n  " + '"gd_title"'
        $c = $c.Replace('"gd_title"', $ins)
    }

    [System.IO.File]::WriteAllText($f.FullName, $c, $utf8)
    Write-Host "guncellendi: $code"
}
Write-Host "Tamamlandi."
