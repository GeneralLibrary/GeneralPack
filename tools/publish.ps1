# Publishes GeneralPack (win-x64, self-contained) and bundles the NSIS toolchain.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\publish.ps1
# Keep this file ASCII-only (PowerShell 5.1 reads BOM-less scripts as ANSI).

param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$publishDir = Join-Path $root "publish"

Write-Host "Publishing to $publishDir"
dotnet publish (Join-Path $root "src\GeneralPack\GeneralPack.csproj") `
    -c $Configuration -r win-x64 --self-contained true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

# Bundle NSIS into publish\tools\nsis so NsisToolchain finds it next to the exe.
$nsisSource = Join-Path $root "tools\nsis"
$nsisTarget = Join-Path $publishDir "tools\nsis"
if (-not (Test-Path (Join-Path $nsisSource "nsis-3.13\makensis.exe"))) {
    Write-Host "NSIS not found under tools\nsis - running get-nsis.ps1 first"
    & (Join-Path $root "tools\get-nsis.ps1")
    if ($LASTEXITCODE -ne 0) { throw "get-nsis.ps1 failed." }
}
New-Item -ItemType Directory -Force -Path (Join-Path $publishDir "tools") | Out-Null
if (Test-Path $nsisTarget) { Remove-Item $nsisTarget -Recurse -Force }
Copy-Item $nsisSource $nsisTarget -Recurse

$makensis = Join-Path $nsisTarget "nsis-3.13\makensis.exe"
& $makensis /VERSION
if ($LASTEXITCODE -ne 0) { throw "bundled makensis check failed." }
Write-Host "Publish complete: $publishDir"
