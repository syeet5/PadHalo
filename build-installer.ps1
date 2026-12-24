param(
    [string]$IsccPath = ''
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$script = Join-Path $root 'installer\PadHalo.iss'
$exe = Join-Path $root 'dist\PadHalo.exe'

if (-not (Test-Path -LiteralPath $script)) {
    throw "Installer script not found: $script"
}
if (-not (Test-Path -LiteralPath $exe)) {
    throw "PadHalo.exe is missing. Run .\build.ps1 first."
}

if (-not $IsccPath) {
    $candidates = @()
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += $cmd.Source }
    $candidates += @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe')
    )
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path -LiteralPath $candidate)) {
            $IsccPath = $candidate
            break
        }
    }
}

if (-not $IsccPath -or -not (Test-Path -LiteralPath $IsccPath)) {
    throw 'Inno Setup (ISCC.exe) was not found. Install it from https://jrsoftware.org/isdl.php or pass -IsccPath.'
}

& $IsccPath $script
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup compiler failed with exit code $LASTEXITCODE."
}

$versionMatch = [regex]::Match((Get-Content -Raw -Encoding UTF8 -LiteralPath $script),
    '(?m)^#define PadHaloVersion "([^"]+)"')
if (-not $versionMatch.Success) {
    throw "Could not read PadHaloVersion from $script."
}
$output = Join-Path $root ("release\PadHalo-Setup-{0}.exe" -f $versionMatch.Groups[1].Value)
if (-not (Test-Path -LiteralPath $output)) {
    throw "Compiler finished but the expected installer was not found: $output"
}

# Keep the same Medium integrity label as dist\PadHalo.exe. This workspace can
# inherit a Low label; launching a Low-labelled setup from a script would make
# the installed process Low as well, and Windows would suppress its tray icon.
$icacls = Join-Path $env:SystemRoot 'System32\icacls.exe'
& $icacls $output /setintegritylevel Medium | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Could not set the installer integrity level (icacls exit $LASTEXITCODE)."
}

$info = Get-Item -LiteralPath $output
$hash = Get-FileHash -LiteralPath $output -Algorithm SHA256
Write-Host ("Built {0} ({1:N0} bytes)" -f $info.FullName, $info.Length)
Write-Host ("SHA256 {0}" -f $hash.Hash)
