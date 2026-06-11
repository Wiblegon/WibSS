# newkeys6.json icindeki anahtarlari tum dil dosyalarina ekler ("gd_title" oncesine).
$ErrorActionPreference = "Stop"
$langDir = Join-Path $PSScriptRoot "..\WibSS\Lang"
$keys = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot "newkeys6.json")) | ConvertFrom-Json
$utf8 = New-Object System.Text.UTF8Encoding($false)

foreach ($f in Get-ChildItem $langDir -Filter *.json) {
    $code = $f.BaseName
    $c = [System.IO.File]::ReadAllText($f.FullName)
    $langObj = $keys.$code
    if (-not $langObj) { $langObj = $keys.en }

    $ins = ""
    foreach ($p in $langObj.PSObject.Properties) {
        if ($c -match ('"' + $p.Name + '"')) { continue }
        $ins += '"' + $p.Name + '": "' + $p.Value + '",' + "`r`n  "
    }
    if ($ins -ne "") {
        $c = $c.Replace('"gd_title"', $ins + '"gd_title"')
        [System.IO.File]::WriteAllText($f.FullName, $c, $utf8)
        Write-Host "guncellendi: $code"
    }
}
Write-Host "Tamamlandi."

