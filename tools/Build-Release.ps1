<#
    Builds the release files into dist\:

        Twinstance.exe                      the program, which also installs itself
        claude-desktop-multi-instance.zip   Open-ClaudeInstance.ps1, README.md, LICENSE, CHANGELOG.md
        SHA256SUMS.txt                      SHA-256 checksums of both
        RELEASE_NOTES.md                    this version's CHANGELOG section plus install steps

    Usage:  powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Release.ps1 [-Tag v1.2.3]
    Needs the .NET SDK. The build stops if the program, the script and -Tag do not have the same version.
#>
param([string]$Tag)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$repoUrl = 'https://github.com/ahsanilya-s/claude-desktop-multi-instance'
$zipName = 'claude-desktop-multi-instance.zip'

$source = Get-Content (Join-Path $repoRoot 'Open-ClaudeInstance.ps1') -Raw
$found = [regex]::Match($source, "\`$ToolVersion = '([^']+)'")
if (-not $found.Success) { throw 'No $ToolVersion line found in Open-ClaudeInstance.ps1.' }
$ver = $found.Groups[1].Value
if ($Tag -and $Tag -ne "v$ver") { throw "Tag '$Tag' does not match the script version $ver (expected v$ver)." }

$project = Join-Path $repoRoot 'src\Twinstance\Twinstance.csproj'
$exeVer = [regex]::Match((Get-Content $project -Raw), '<Version>([^<]+)</Version>').Groups[1].Value
if ($exeVer -ne $ver) { throw "The program has version $exeVer but the script has $ver." }

$changelog = Get-Content (Join-Path $repoRoot 'CHANGELOG.md') -Raw
$section = [regex]::Match($changelog, "(?ms)^## \[$([regex]::Escape($ver))\][^\r\n]*\r?\n(.*?)(?=^## \[|^\[[^\]]+\]: |\z)")
if (-not $section.Success) { throw "CHANGELOG.md has no section for $ver." }

$dist = Join-Path $repoRoot 'dist'
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
$stage = Join-Path $dist 'stage'
New-Item -ItemType Directory -Force -Path $stage | Out-Null
foreach ($f in 'Open-ClaudeInstance.ps1', 'docs\POWERSHELL.md', 'LICENSE', 'CHANGELOG.md') {
    Copy-Item (Join-Path $repoRoot $f) $stage
}
Rename-Item (Join-Path $stage 'POWERSHELL.md') 'README.md'
$zip = Join-Path $dist $zipName
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Remove-Item $stage -Recurse -Force

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source
if (-not $dotnet) { $dotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe' }
$out = Join-Path $dist 'build'
& $dotnet build $project -c Release -o $out --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'The program did not build.' }
$exe = Join-Path $dist 'Twinstance.exe'
Copy-Item (Join-Path $out 'Twinstance.exe') $exe
Remove-Item $out -Recurse -Force

$exeHash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $dist 'SHA256SUMS.txt'), "$exeHash  Twinstance.exe`n$hash  $zipName`n", $utf8)

$notes = @"
$($section.Groups[1].Value.Trim())

### Install or update

Download **Twinstance.exe** below, open it and choose **Install**. You need Windows 10 or 11 and
[Claude Desktop](https://claude.com/download). It is not code-signed, so Windows may ask first: compare the checksum, then
choose **More info** and **Run anyway**. Existing instances, names and sign-ins are kept.

The zip holds the older PowerShell version: [guide]($repoUrl/blob/v$ver/docs/POWERSHELL.md).

SHA-256 of ``Twinstance.exe``: ``$exeHash``

Unofficial community tool, not made or endorsed by Anthropic. Full guide: [README]($repoUrl#readme).
"@
[IO.File]::WriteAllText((Join-Path $dist 'RELEASE_NOTES.md'), $notes.Replace("`r`n", "`n"), $utf8)

Write-Host "Built Twinstance $ver"
Get-ChildItem $dist | ForEach-Object { Write-Host ('  {0,-36} {1,8} bytes' -f $_.Name, $_.Length) }
Write-Host "  SHA-256 of the exe $exeHash"
