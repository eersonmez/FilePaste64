[CmdletBinding()]
param(
    [string]$InstallDir = "$env:LOCALAPPDATA\FilePaste64",
    [switch]$KeepInstallDir
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$targetExe = Join-Path $InstallDir "FilePaste64.exe"

if (Test-Path -LiteralPath $targetExe) {
    & $targetExe uninstall
    if ($LASTEXITCODE -ne 0) {
        throw "Explorer integration uninstall failed."
    }

    Remove-Item -LiteralPath $targetExe -Force
    Write-Host "Removed FilePaste64 executable from $targetExe"
}
else {
    Write-Host "FilePaste64 executable was not found at $targetExe"
}

if (-not $KeepInstallDir -and (Test-Path -LiteralPath $InstallDir)) {
    $remaining = Get-ChildItem -LiteralPath $InstallDir -Force -ErrorAction SilentlyContinue
    if ($null -eq $remaining) {
        Remove-Item -LiteralPath $InstallDir -Force
        Write-Host "Removed empty install directory $InstallDir"
    }
}
