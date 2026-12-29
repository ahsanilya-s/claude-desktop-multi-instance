# Draws docs\assets\social-card.png (1200 x 630) from the dashboard picture. No Claude artwork is used.
Add-Type -AssemblyName System.Drawing
$assets = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\docs\assets'))
$shot = [System.Drawing.Image]::FromFile((Join-Path $assets 'dashboard.png'))
$card = New-Object System.Drawing.Bitmap 1200, 630
$g = [System.Drawing.Graphics]::FromImage($card)
$g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.TextRenderingHint = 'AntiAlias'
$g.Clear([System.Drawing.Color]::White)
$big = New-Object System.Drawing.Font 'Segoe UI', 30, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
$small = New-Object System.Drawing.Font 'Segoe UI', 21, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$ink = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#111418'))
$muted = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#565B63'))
$g.DrawString('Twinstance: several Claude Desktop accounts side by side on Windows', $big, $ink, 40, 26)
$g.DrawString('Free and open source. Unofficial: not made or endorsed by Anthropic.', $small, $muted, 41, 70)
$h = [int](1120 * $shot.Height / $shot.Width)
$g.DrawImage($shot, 40, 114, 1120, $h)
$g.DrawRectangle((New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#DFE2E6')), 2), 40, 114, 1120, $h)
$g.Dispose(); $shot.Dispose()
$card.Save((Join-Path $assets 'social-card.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$card.Dispose()
