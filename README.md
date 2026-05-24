# FilePaste64

FilePaste64 copies one Windows file into a Base64 text clipboard envelope and restores it back to a file from that envelope. It is designed for remote desktop and locked-down transfer cases where text clipboard sync is available but file transfer is not.

The published build is a single `win-x64` NativeAOT executable. It installs per-user Explorer context-menu entries under `HKCU`, does not require .NET to be installed on the target computer, and uses the Windows subsystem so Explorer actions do not open a console window.

## Install

Install the latest public release:

```powershell
iwr https://github.com/eersonmez/FilePaste64/releases/latest/download/install-filepaste64.ps1 -OutFile $env:TEMP\install-filepaste64.ps1
powershell -ExecutionPolicy Bypass -File $env:TEMP\install-filepaste64.ps1
```

The installer downloads `FilePaste64.exe`, verifies `FilePaste64.exe.sha256`, installs the executable to:

```text
%LOCALAPPDATA%\FilePaste64\FilePaste64.exe
```

It then runs:

```powershell
%LOCALAPPDATA%\FilePaste64\FilePaste64.exe install --exe %LOCALAPPDATA%\FilePaste64\FilePaste64.exe
```

To install a specific release tag:

```powershell
powershell -ExecutionPolicy Bypass -File $env:TEMP\install-filepaste64.ps1 -Version v0.1.1
```

## Uninstall

```powershell
iwr https://github.com/eersonmez/FilePaste64/releases/latest/download/uninstall-filepaste64.ps1 -OutFile $env:TEMP\uninstall-filepaste64.ps1
powershell -ExecutionPolicy Bypass -File $env:TEMP\uninstall-filepaste64.ps1
```

## Usage

```powershell
FilePaste64.exe copy <file> [--allow-large] [--no-ui]
FilePaste64.exe paste <folder> [--overwrite ask|yes|no] [--no-ui]
FilePaste64.exe install [--exe <path>]
FilePaste64.exe uninstall
FilePaste64.exe --help
FilePaste64.exe --version
```

Explorer integration adds:

- `Copy File as Base64` on files.
- `Paste Base64 as File` on folders and folder backgrounds.

## Build

```powershell
dotnet test
dotnet publish .\src\FilePaste64\FilePaste64.csproj -c Release -r win-x64
```

NativeAOT publishing on Windows requires the Microsoft C++ toolchain from Visual Studio or Build Tools with the Desktop development workload.
