# Downloads NSIS into tools/nsis so the app does not require a system-wide install.
# NSIS is zlib/libpng licensed and may be redistributed with GeneralPack.
#
# Usage:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\get-nsis.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\get-nsis.ps1 -Version 3.13 -NoProxy
#
# Notes:
#   - Keep this file ASCII-only: PowerShell 5.1 reads BOM-less scripts as ANSI.
#   - Default proxy is the local v2rayN SOCKS port; SourceForge is unreachable
#     directly on this machine. Use -NoProxy on a clean network.

param(
    [string]$Version = "3.13",
    [string]$Proxy = "socks5h://127.0.0.1:10808",
    [switch]$NoProxy
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outRoot = Join-Path $root "nsis"
$zipPath = Join-Path $outRoot ("nsis-{0}.zip" -f $Version)
$dirName = "nsis-$Version"
$dirPath = Join-Path $outRoot $dirName
$makensis = Join-Path $dirPath "makensis.exe"

if (Test-Path $makensis) {
    Write-Host "NSIS already present: $makensis"
    & $makensis /VERSION
    exit 0
}

New-Item -ItemType Directory -Force -Path $outRoot | Out-Null

$url = "https://downloads.sourceforge.net/project/nsis/NSIS%203/$Version/nsis-$Version.zip"
Write-Host "Downloading $url"
$curlArgs = @("-sSL", "--fail", "-o", $zipPath)
if (-not $NoProxy) { $curlArgs += @("--proxy", $Proxy) }
$curlArgs += $url
& curl.exe @curlArgs
if ($LASTEXITCODE -ne 0) {
    throw "Download failed (curl exit $LASTEXITCODE). Check network or pass -NoProxy / a different -Proxy."
}
if (-not (Test-Path $zipPath) -or ((Get-Item $zipPath).Length -lt 1MB)) {
    throw "Downloaded zip is missing or suspiciously small."
}

Write-Host "Extracting to $outRoot"
Expand-Archive -Path $zipPath -DestinationPath $outRoot -Force
Remove-Item $zipPath -Force

if (-not (Test-Path $makensis)) {
    throw "makensis.exe not found at $makensis after extraction. Inspect the zip layout."
}
& $makensis /VERSION
if ($LASTEXITCODE -ne 0) { throw "makensis /VERSION failed." }
Write-Host "NSIS $Version ready at $dirPath"
