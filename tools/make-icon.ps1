# Wib'SS uygulama simgesini (icon.ico) uretir.
# Mavi degrade yuvarlatilmis kare + beyaz vizor koseleri + merkez nokta.
Add-Type -AssemblyName System.Drawing

$outPath = Join-Path $PSScriptRoot "..\WibSS\Assets\icon.ico"
$outDir = Split-Path $outPath -Parent
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Force $outDir | Out-Null }

function New-IconPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    # Yuvarlatilmis kare arka plan
    $m = [Math]::Max(1, [int]($size * 0.04))
    $r = [int]($size * 0.24)
    $w = $size - 2 * $m
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($m, $m, $r, $r, 180, 90)
    $path.AddArc($m + $w - $r, $m, $r, $r, 270, 90)
    $path.AddArc($m + $w - $r, $m + $w - $r, $r, $r, 0, 90)
    $path.AddArc($m, $m + $w - $r, $r, $r, 90, 90)
    $path.CloseFigure()

    $c1 = [System.Drawing.Color]::FromArgb(255, 101, 148, 255)
    $c2 = [System.Drawing.Color]::FromArgb(255, 49, 96, 208)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point(0, 0)),
        (New-Object System.Drawing.Point($size, $size)), $c1, $c2)
    $g.FillPath($grad, $path)

    # Vizor koseleri
    $pw = [Math]::Max(1.6, $size * 0.075)
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $pw)
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $inset = $size * 0.28
    $len = $size * 0.14
    $L = $inset; $R = $size - $inset; $T = $inset; $B = $size - $inset

    # sol ust
    $g.DrawLine($pen, $L, $T + $len, $L, $T); $g.DrawLine($pen, $L, $T, $L + $len, $T)
    # sag ust
    $g.DrawLine($pen, $R - $len, $T, $R, $T); $g.DrawLine($pen, $R, $T, $R, $T + $len)
    # sag alt
    $g.DrawLine($pen, $R, $B - $len, $R, $B); $g.DrawLine($pen, $R, $B, $R - $len, $B)
    # sol alt
    $g.DrawLine($pen, $L + $len, $B, $L, $B); $g.DrawLine($pen, $L, $B, $L, $B - $len)

    # merkez nokta
    $dot = $size * 0.07
    $cx = $size / 2.0
    $brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $g.FillEllipse($brush, $cx - $dot, $cx - $dot, $dot * 2, $dot * 2)

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return ,$ms.ToArray()
}

$sizes = @(16, 24, 32, 48, 64, 256)
$pngs = @()
foreach ($s in $sizes) { $pngs += ,(New-IconPng $s) }

# ICO kapsayicisini elle yaz (PNG gomulu girdiler)
$fs = [System.IO.File]::Create($outPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)              # reserved
$bw.Write([UInt16]1)              # type: icon
$bw.Write([UInt16]$sizes.Count)   # count

$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $b = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([Byte]$b)           # width
    $bw.Write([Byte]$b)           # height
    $bw.Write([Byte]0)            # palette
    $bw.Write([Byte]0)            # reserved
    $bw.Write([UInt16]1)          # planes
    $bw.Write([UInt16]32)         # bpp
    $bw.Write([UInt32]$pngs[$i].Length)
    $bw.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Close()
$fs.Close()

Write-Host "icon.ico uretildi: $outPath"
