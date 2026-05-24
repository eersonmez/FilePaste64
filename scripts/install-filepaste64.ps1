[CmdletBinding()]
param(
    [string]$Repository = "eersonmez/FilePaste64",
    [string]$Version = "latest",
    [string]$InstallDir = "$env:LOCALAPPDATA\FilePaste64",
    [switch]$SkipExplorerIntegration
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

function Get-ReleaseAssetBaseUrl {
    param(
        [string]$Repository,
        [string]$Version
    )

    if ($Version -eq "latest") {
        return "https://github.com/$Repository/releases/latest/download"
    }

    return "https://github.com/$Repository/releases/download/$Version"
}

function Read-ExpectedHash {
    param([string]$Path)

    $content = Get-Content -LiteralPath $Path -Raw
    $hash = ($content -split "\s+")[0]
    if ($hash -notmatch "^[A-Fa-f0-9]{64}$") {
        throw "Downloaded checksum file did not contain a SHA-256 hash."
    }

    return $hash.ToUpperInvariant()
}

if ([string]::IsNullOrWhiteSpace($Repository)) {
    throw "Repository is required. Use the owner/name format, for example eersonmez/FilePaste64."
}

$baseUrl = Get-ReleaseAssetBaseUrl -Repository $Repository -Version $Version
$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("filepaste64-install-" + [guid]::NewGuid().ToString("N"))
$downloadedExe = Join-Path $tempDir "FilePaste64.exe"
$downloadedHash = Join-Path $tempDir "FilePaste64.exe.sha256"
$targetExe = Join-Path $InstallDir "FilePaste64.exe"

New-Item -ItemType Directory -Path $tempDir -Force | Out-Null

try {
    Write-Host "Downloading FilePaste64 from $baseUrl"
    Invoke-WebRequest -UseBasicParsing -Uri "$baseUrl/FilePaste64.exe" -OutFile $downloadedExe
    Invoke-WebRequest -UseBasicParsing -Uri "$baseUrl/FilePaste64.exe.sha256" -OutFile $downloadedHash

    $expectedHash = Read-ExpectedHash -Path $downloadedHash
    $actualHash = (Get-FileHash -LiteralPath $downloadedExe -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($actualHash -ne $expectedHash) {
        throw "SHA-256 verification failed. Expected $expectedHash but downloaded $actualHash."
    }

    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    Move-Item -LiteralPath $downloadedExe -Destination $targetExe -Force
    Unblock-File -LiteralPath $targetExe -ErrorAction SilentlyContinue

    $versionOutput = & $targetExe --version
    if ($LASTEXITCODE -ne 0) {
        throw "Installed executable failed to run --version."
    }

    if (-not $SkipExplorerIntegration) {
        & $targetExe install --exe $targetExe
        if ($LASTEXITCODE -ne 0) {
            throw "Explorer integration install failed."
        }
    }

    Write-Host $versionOutput
    Write-Host "Installed FilePaste64 to $targetExe"
    if ($SkipExplorerIntegration) {
        Write-Host "Explorer integration was skipped."
    }
}
finally {
    Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
}
