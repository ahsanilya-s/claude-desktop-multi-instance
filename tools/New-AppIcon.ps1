# Draws the app's own icon: two overlapping windows. No Claude artwork is used.
param([string]$Path = (Join-Path $PSScriptRoot '..\src\Twinstance\Assets\app.ico'))
Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 48, 64, 256
function New-RoundPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    , $p
}
$pictures = foreach ($s in $sizes) {
    $b = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $u = $s / 32.0
    $back = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#1E3A8A'))
    $front = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#3B82F6'))
    $g.FillPath($back, (New-RoundPath (2 * $u) (3 * $u) (20 * $u) (18 * $u) (4 * $u)))
    $g.FillPath([System.Drawing.Brushes]::White, (New-RoundPath (8.6 * $u) (9.6 * $u) (22.8 * $u) (20.8 * $u) (5 * $u)))
    $g.FillPath($front, (New-RoundPath (10 * $u) (11 * $u) (20 * $u) (18 * $u) (4 * $u)))
    $g.FillRectangle([System.Drawing.Brushes]::White, [single](13 * $u), [single](15 * $u), [single](14 * $u), [single](2 * $u))
    $m = New-Object System.IO.MemoryStream
    $b.Save($m, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $b.Dispose()
    , $m.ToArray()
}
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$at = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $edge = [byte]($sizes[$i] % 256)
    $w.Write($edge); $w.Write($edge); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pictures[$i].Length); $w.Write([uint32]$at); $at += $pictures[$i].Length
}
foreach ($p in $pictures) { $w.Write([byte[]]$p) }
$w.Flush()
[System.IO.File]::WriteAllBytes([System.IO.Path]::GetFullPath($Path), $out.ToArray())
