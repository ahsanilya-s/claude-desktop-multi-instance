<#
    Draws the picker with sample data and saves docs\assets\picker.png. The picker is drawn off-screen,
    and the icons use a plain placeholder picture, so no Anthropic artwork ends up in the repository.

        powershell -NoProfile -ExecutionPolicy Bypass -File tools\New-Screenshot.ps1

    Nothing outside a temporary folder is changed: APPDATA and LOCALAPPDATA point there while it runs.
#>
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$outFile = Join-Path $repoRoot 'docs\assets\picker.png'
$work = Join-Path ([IO.Path]::GetTempPath()) ('cdmi-shot-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
$savedEnv = @{ APPDATA = $env:APPDATA; LOCALAPPDATA = $env:LOCALAPPDATA }
New-Item -ItemType Directory -Path $work | Out-Null
try {
    Copy-Item (Join-Path $repoRoot 'Open-ClaudeInstance.ps1') $work
    $env:APPDATA = Join-Path $work 'Roaming'
    $env:LOCALAPPDATA = Join-Path $work 'Local'
    New-Item -ItemType Directory -Force -Path $env:APPDATA, $env:LOCALAPPDATA | Out-Null
    . (Join-Path $work 'Open-ClaudeInstance.ps1')
    # Before anything is drawn, so the picture matches the picker on a high-DPI screen.
    [void][ClaudeInstWin]::SetProcessDPIAware()

    # Placeholder base picture: a plain rounded square.
    $bmp = New-Object System.Drawing.Bitmap(256, 256)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $shape = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = 64
    $shape.AddArc(8, 8, $r, $r, 180, 90); $shape.AddArc(248 - $r, 8, $r, $r, 270, 90)
    $shape.AddArc(248 - $r, 248 - $r, $r, $r, 0, 90); $shape.AddArc(8, 248 - $r, $r, $r, 90, 90)
    $shape.CloseFigure()
    $fillBrush = New-Object System.Drawing.SolidBrush([System.Drawing.ColorTranslator]::FromHtml('#94A3B8'))
    $g.FillPath($fillBrush, $shape)
    $fillBrush.Dispose(); $shape.Dispose(); $g.Dispose()
    $bmp.Save($BasePng, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()

    # Sample setup: Claude 2 "Work" is open, Claude 3 "Client A" is closed, Claude 4 is new.
    function Get-ClaudePackage { $null }
    function Get-ClaudeExe { $null }
    Save-Config ([pscustomobject]@{ mainLabel = 'Personal'; instances = @(
        [pscustomobject]@{ name = 'Instance2'; number = 2; label = 'Work'; shortcut = '' }
        [pscustomobject]@{ name = 'Instance3'; number = 3; label = 'Client A'; shortcut = '' }
        [pscustomobject]@{ name = 'Instance4'; number = 4; label = ''; shortcut = '' }
    ) })
    $sampleRunning = @(
        [pscustomobject]@{ ProcessId = 1; CreationDate = (Get-Date); CommandLine = 'claude.exe' }
        [pscustomobject]@{ ProcessId = 2; CreationDate = (Get-Date); CommandLine = "claude.exe --user-data-dir=`"$(Get-InstanceDir 'Instance2')`"" }
    )
    function Get-ClaudeAppProcess { $sampleRunning }
    function Test-SignedIn([string]$Dir) { $Dir -notlike '*Instance4' }

    New-BadgeIcon ([string][char]0x2261) '#334155' (Join-Path $IconDir 'claude-picker.ico')
    New-Item -ItemType Directory -Force -Path (Split-Path $outFile) | Out-Null
    Show-Picker $outFile
    Write-Host "Saved $outFile"
} finally {
    $env:APPDATA = $savedEnv.APPDATA
    $env:LOCALAPPDATA = $savedEnv.LOCALAPPDATA
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
