[CmdletBinding()]
param(
    [string]$InstallDir = "$env:LOCALAPPDATA\FilePaste64",
    [switch]$KeepInstallDir
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function ConvertTo-CommandLineArgument {
    param([string]$Argument)

    if ($Argument -notmatch "[\s`"]") {
        return $Argument
    }

    return '"' + ($Argument -replace '"', '\"') + '"'
}

function Invoke-FilePaste64 {
    param(
        [string]$FilePath,
        [string[]]$Arguments,
        [string]$FailureMessage
    )

    $argumentList = ($Arguments | ForEach-Object { ConvertTo-CommandLineArgument -Argument $_ }) -join " "
    $process = Start-Process -FilePath $FilePath -ArgumentList $argumentList -Wait -PassThru -WindowStyle Hidden
    if ($process.ExitCode -ne 0) {
        throw "$FailureMessage Exit code: $($process.ExitCode)."
    }
}

$targetExe = Join-Path $InstallDir "FilePaste64.exe"

if (Test-Path -LiteralPath $targetExe) {
    Invoke-FilePaste64 -FilePath $targetExe -Arguments @("uninstall") -FailureMessage "Explorer integration uninstall failed."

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
