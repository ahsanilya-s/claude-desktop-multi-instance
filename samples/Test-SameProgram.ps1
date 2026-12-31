<#
    Shows that a change to the source did not change the program: builds a project as it was at two commits and compares
    what comes out, byte for byte. For changes that should only move, wrap or reformat code.
    The note: notes/reformat-without-changing.md

    Usage:  powershell -NoProfile -ExecutionPolicy Bypass -File samples\Test-SameProgram.ps1 `
                -Project src\Twinstance\Twinstance.csproj -Before main [-After HEAD]

    Needs git and the .NET SDK. It works in a temporary folder and leaves the repository alone.
    Renamed files, new members and changed texts make a difference, and so does a call of Debug.Assert in a debug build.
#>
param(
    [Parameter(Mandatory = $true)][string]$Project,
    [Parameter(Mandatory = $true)][string]$Before,
    [string]$After = 'HEAD'
)

$ErrorActionPreference = 'Stop'
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source
if (-not $dotnet) { $dotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe' }
$work = Join-Path ([IO.Path]::GetTempPath()) ('same-' + [guid]::NewGuid().ToString('N'))

# Builds the project as it was at one commit and returns the hash of every file that comes out.
function Get-Build([string]$path, [string]$commit, [string]$name) {
    $source = Join-Path $work "$name-source"; $out = Join-Path $work "$name-out"
    & git archive --format=zip -o "$source.zip" $commit
    if ($LASTEXITCODE -ne 0) { throw "git does not know the commit '$commit'." }
    Expand-Archive -LiteralPath "$source.zip" -DestinationPath $source

    # A build is the same twice only if nothing in it tells when, where and from which commit it was made.
    & $dotnet build (Join-Path $source $path) -c Release -o $out --nologo -v quiet -nodeReuse:false `
        -p:Deterministic=true "-p:PathMap=$source=/source" -p:DebugType=none `
        -p:IncludeSourceRevisionInInformationalVersion=false | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$commit does not build." }
    $files = @{}
    foreach ($f in Get-ChildItem -LiteralPath $out -Recurse -File) {
        $files[$f.FullName.Substring($out.Length + 1)] = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash
    }
    return $files
}

New-Item -ItemType Directory -Path $work | Out-Null
try {
    $old = Get-Build $Project $Before 'before'
    $new = Get-Build $Project $After 'after'
    $different = @(@($old.Keys) + @($new.Keys) | Sort-Object -Unique | Where-Object { $old[$_] -ne $new[$_] })
    if ($different.Count -gt 0) {
        $different | ForEach-Object { Write-Host "  different: $_" }
        throw "$($different.Count) of $($new.Count) files are different."
    }
    Write-Host "The same: $($new.Count) files, byte for byte"
}
finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}
