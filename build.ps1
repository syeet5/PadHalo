param(
    [switch]$RebuildIcon
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$assets = Join-Path $root 'assets'
$dist = Join-Path $root 'dist'
$icon = Join-Path $assets 'app.ico'
$manifest = Join-Path $root 'app.manifest'
$output = Join-Path $dist 'PadHalo.exe'
$tempOutput = Join-Path $dist 'PadHalo.build.exe'

[System.IO.Directory]::CreateDirectory($dist) | Out-Null

if ($RebuildIcon -or -not (Test-Path -LiteralPath $icon)) {
    $iconScript = Join-Path $root 'tools\make-icon.ps1'
    & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" `
        -NoProfile -ExecutionPolicy Bypass -File $iconScript
    if ($LASTEXITCODE -ne 0) {
        throw "Icon generation failed with exit code $LASTEXITCODE"
    }
}

$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    $csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) {
    throw 'No .NET Framework 4.x C# compiler was found.'
}

if (Test-Path -LiteralPath $tempOutput) {
    Remove-Item -LiteralPath $tempOutput -Force
}

$sources = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName })
$compilerArgs = @(
    '/nologo'
    '/target:winexe'
    '/optimize+'
    '/debug-'
    '/platform:anycpu'
    '/warn:4'
    '/langversion:5'
    '/codepage:65001'
    "/win32manifest:$manifest"
    "/win32icon:$icon"
    "/resource:$icon,PadHalo.app.ico"
    '/r:System.dll'
    '/r:System.Drawing.dll'
    '/r:System.Management.dll'
    '/r:System.Web.Extensions.dll'
    '/r:System.Windows.Forms.dll'
    "/out:$tempOutput"
) + $sources

& $csc @compilerArgs
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Move-Item -LiteralPath $tempOutput -Destination $output -Force

# This workspace carries a Low mandatory-integrity label. A process launched
# from a Low-labelled executable also runs at Low integrity, where Windows
# blocks Shell_NotifyIcon (no tray icon). Re-label the finished exe Medium so
# normal launches can register the tray icon.
$icacls = Join-Path $env:SystemRoot 'System32\icacls.exe'
& $icacls $output /setintegritylevel Medium | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Could not set the executable's integrity level to Medium (icacls exit $LASTEXITCODE)."
}

$licenseSource = Join-Path $root 'LICENSE.txt'
$licenseTarget = Join-Path $dist 'LICENSE.txt'
if (Test-Path -LiteralPath $licenseSource) {
    Copy-Item -LiteralPath $licenseSource -Destination $licenseTarget -Force
}

$info = Get-Item -LiteralPath $output
Write-Host ("Built {0} ({1:N0} bytes), integrity=Medium" -f $info.FullName, $info.Length)
