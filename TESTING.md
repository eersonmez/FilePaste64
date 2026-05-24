# FilePaste64 Testing Plan

## Automated Checks

Run the default suite before every release:

```powershell
dotnet test
dotnet publish .\src\FilePaste64\FilePaste64.csproj -c Release -r win-x64
```

The default tests cover envelope serialization and parsing, Base64 and SHA-256 validation, filename sanitization, size policy decisions, command routing, copy/paste command behavior, overwrite modes, invalid clipboard content, and no-write-on-failure behavior.

## Opt-In Windows Integration Checks

These tests touch the real Windows clipboard and HKCU Explorer registry keys, so they are opt-in:

```powershell
$env:FILEPASTE64_RUN_WINDOWS_INTEGRATION_TESTS = '1'
dotnet test --filter WindowsIntegrationOptInTests
Remove-Item Env:\FILEPASTE64_RUN_WINDOWS_INTEGRATION_TESTS
```

The registry test snapshots and restores FilePaste64-owned keys. It still should not be run while manually testing a different FilePaste64 installation.

## Required Local Explorer Real-Usage Test

1. Publish the NativeAOT executable:

   ```powershell
   dotnet publish .\src\FilePaste64\FilePaste64.csproj -c Release -r win-x64
   ```

2. Install the per-user Explorer verbs:

   ```powershell
   .\src\FilePaste64\bin\Release\net10.0-windows\win-x64\publish\FilePaste64.exe install --exe .\src\FilePaste64\bin\Release\net10.0-windows\win-x64\publish\FilePaste64.exe
   ```

3. Create or select a small binary test file, right-click it in File Explorer, and choose **Copy File as Base64**.
4. Open a different destination folder, right-click the folder background, and choose **Paste Base64 as File**.
5. Verify the restored filename, byte length, and SHA-256 match the source:

   ```powershell
   Get-FileHash .\source.bin -Algorithm SHA256
   Get-FileHash .\destination\source.bin -Algorithm SHA256
   ```

6. Repeat paste with an existing destination file. Cancel once and verify the existing file is unchanged, then accept overwrite and verify the hash matches the source.
7. Put plain invalid text on the clipboard, run **Paste Base64 as File**, and verify no file is written.
8. Uninstall the Explorer verbs:

   ```powershell
   .\src\FilePaste64\bin\Release\net10.0-windows\win-x64\publish\FilePaste64.exe uninstall
   ```

9. Confirm the FilePaste64 context-menu entries are gone.

## Release Gates

- `dotnet test` passes.
- NativeAOT publish succeeds without trim/AOT warnings.
- Published `FilePaste64.exe` runs `--help` and `--version`.
- Published `FilePaste64.exe` is no larger than 8 MiB, excluding PDB files.
- Required local Explorer real-usage test passes.
