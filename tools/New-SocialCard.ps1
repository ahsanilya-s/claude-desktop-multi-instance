<#
    Draws the pictures that messengers and social networks show next to a shared link (1200 x 630):

        docs\assets\social-card.png     the program, from the dashboard picture
        docs\assets\card-notes.png      the list of notes, from notes\README.md
        docs\assets\card-ideas.png      the list of ideas, from ideas\README.md

    Run it after a change to one of these. No Claude artwork is used.
#>
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root 'docs\assets'

function Get-Font([int]$size, [string]$style) {
    New-Object System.Drawing.Font 'Segoe UI', $size, ([System.Drawing.FontStyle]$style), ([System.Drawing.GraphicsUnit]::Pixel)
}

function Get-Brush([string]$color) {
    New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($color))
}

# An empty card with a title and a line below it. $draw gets the canvas.
function Save-Card([string]$name, [string]$title, [string]$line, [scriptblock]$draw) {
    $card = New-Object System.Drawing.Bitmap 1200, 630
    $g = [System.Drawing.Graphics]::FromImage($card)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.TextRenderingHint = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::White)

    # A long title gets smaller until it fits on one line.
    $size = 40
    while ($size -gt 24 -and $g.MeasureString($title, (Get-Font $size 'Bold')).Width -gt 1120) { $size-- }
    $g.DrawString($title, (Get-Font $size 'Bold'), (Get-Brush '#111418'), 40, 26 + (40 - $size) / 2)
    $g.DrawString($line, (Get-Font 21 'Regular'), (Get-Brush '#565B63'), 42, 78)
    & $draw $g
    $g.Dispose()
    $card.Save((Join-Path $assets $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $card.Dispose()
    Write-Host "Saved $name"
}

$shot = [System.Drawing.Image]::FromFile((Join-Path $assets 'dashboard.png'))
Save-Card 'social-card.png' 'Twinstance: several Claude Desktop accounts side by side on Windows' 'Free and open source. Unofficial: not made or endorsed by Anthropic.' {
    param($g)
    $height = [int](1120 * $shot.Height / $shot.Width)
    $g.DrawImage($shot, 40, 118, 1120, $height)
    $g.DrawRectangle((New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml('#DFE2E6')), 2), 40, 118, 1120, $height)
}
$shot.Dispose()

foreach ($folder in 'notes', 'ideas') {
    $text = [IO.File]::ReadAllText((Join-Path $root "$folder\README.md"))
    $title = [regex]::Match($text, '(?m)^# (.+?)\r?$').Groups[1].Value
    $list = [regex]::Match($text, '(?s)<!-- list -->.*?<!-- end -->').Value
    $names = @([regex]::Matches($list, '(?m)^\| \[((?:[^\[\]]|\[[^\]]*\])+)\]\(') | ForEach-Object { $_.Groups[1].Value.Replace('`', '') })
    $line = if ($folder -eq 'ideas') { 'The problem, sources, what exists already, a first version, and what to measure' } else { 'What does not work, what does, how it was tested, and code to copy' }
    Save-Card "card-$folder.png" $title $line {
        param($g)
        $half = [Math]::Ceiling($names.Count / 2)
        $step = 440 / $half
        for ($i = 0; $i -lt $names.Count; $i++) {
            $x = if ($i -lt $half) { 40 } else { 612 }
            $y = 128 + ($i % $half) * $step
            $g.FillEllipse((Get-Brush '#1D4ED8'), $x + 3, $y + 10, 8, 8)
            $box = New-Object System.Drawing.RectangleF ($x + 20), $y, 535, $step
            $g.DrawString($names[$i], (Get-Font 19 'Regular'), (Get-Brush '#111418'), $box)
        }
        $g.DrawString("ahsanilya-s.github.io/claude-desktop-multi-instance/$folder", (Get-Font 19 'Regular'), (Get-Brush '#565B63'), 41, 584)
    }
}
