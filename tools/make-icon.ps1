# Renders the Beamly projector glyph at several sizes into assets/beamly.ico (PNG-compressed ICO entries).
param([string]$Out = (Join-Path $PSScriptRoot '..\assets\beamly.ico'))
Add-Type -AssemblyName System.Drawing
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $k = $s / 32.0
    $body = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(235, 235, 235))
    $lens = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(40, 150, 220))
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(50, 50, 50)), ([Math]::Max(1, 2 * $k))
    $g.FillRectangle($body, 3 * $k, 9 * $k, 26 * $k, 15 * $k)
    $g.DrawRectangle($pen, 3 * $k, 9 * $k, 26 * $k, 15 * $k)
    $g.FillEllipse($lens, 16 * $k, 10 * $k, 12 * $k, 12 * $k)
    $g.DrawEllipse($pen, 16 * $k, 10 * $k, 12 * $k, 12 * $k)
    $g.FillRectangle($lens, 6 * $k, 13 * $k, 7 * $k, 3 * $k)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}
$fs = [System.IO.File]::Create($Out)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Close()
"Wrote $Out"
