# FilePaste64 NativeAOT MVP Plan

## Summary
- Build FilePaste64 from scratch in `C:\Development\FilePaste64`; the repo currently has no source files.
- Implement a small C#/.NET Windows tool published as NativeAOT `win-x64`, with no runtime NuGet dependencies and no WinForms/WPF/COM shell extension.
- Use per-user Explorer registry verbs for v1 and require local Explorer real-usage validation before calling the MVP complete.
- NativeAOT publish is a hard requirement. The current machine does not expose `cl.exe`/`link.exe`, so install or activate Visual Studio 2022 Build Tools with “Desktop development with C++” before final publish, per Microsoft’s [NativeAOT prerequisites](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/).

## Key Changes
- Create a .NET solution with an app project plus test project. Target `net10.0-windows`, publish with `PublishAot=true`, `RuntimeIdentifier=win-x64`, `SelfContained=true`, `InvariantGlobalization=true`, `OptimizationPreference=Size`, and AOT/trim warnings treated as build failures.
- Keep the app AOT-friendly: manual argument parsing, no reflection serialization, no `System.CommandLine`, no WinForms/WPF, no COM, and Win32 P/Invoke for clipboard and message boxes.
- Public CLI:
  - `FilePaste64.exe copy <file> [--allow-large] [--no-ui]`
  - `FilePaste64.exe paste <folder> [--overwrite ask|yes|no] [--no-ui]`
  - `FilePaste64.exe install [--exe <path>]`
  - `FilePaste64.exe uninstall`
  - `FilePaste64.exe --help` and `--version`
- Envelope format:
  - Begin/end markers: `-----BEGIN FILEPASTE64 v1-----` and `-----END FILEPASTE64 v1-----`
  - Required metadata: `name`, `size`, `sha256`, `encoding=base64`
  - `name` is UTF-8 percent-encoded so metadata remains ASCII.
  - Payload is standard Base64, wrapped for readability; parser ignores payload whitespace.
  - Paste rejects missing, duplicate, malformed, or mismatched metadata and never writes outside the selected folder.
- Explorer integration:
  - Register HKCU verbs under `Software\Classes\*\shell`, `Directory\shell`, and `Directory\Background\shell`.
  - Copy command: `"FilePaste64.exe" copy "%1"`
  - Paste command: `"FilePaste64.exe" paste "%1"` for folders and `"FilePaste64.exe" paste "%V"` for folder background.
  - Set copy verb `MultiSelectModel=Single`; uninstall removes only FilePaste64-owned keys.

## Behavior
- Copy reads one file, blocks above 50 MB unless `--allow-large`, warns above 10 MB, computes SHA-256, writes a Unicode text envelope to the clipboard, and reports success/failure through message box unless `--no-ui`.
- Paste reads Unicode clipboard text, parses the envelope, decodes Base64, verifies size and SHA-256 before final write, sanitizes the filename, and handles overwrite by `ask|yes|no`.
- Filename sanitization strips path components, replaces invalid Windows filename characters with `_`, trims trailing dots/spaces, prefixes reserved device names, and falls back to `filepaste64.bin` if empty.
- Use deterministic exit codes: `0` success, `1` usage, `2` file/path error, `3` clipboard error, `4` invalid envelope, `5` verification failure, `6` overwrite cancelled, `7` registry install/uninstall error.

## Test Plan
- Automated unit tests:
  - Envelope round trip for binary payloads, empty file, CRLF/LF handling, payload whitespace, Unicode filename, long filename, and exact SHA-256/size preservation.
  - Invalid envelopes: wrong marker/version, missing key, duplicate key, unknown encoding, invalid size, bad hex hash, malformed Base64, size mismatch, hash mismatch.
  - Filename sanitization: traversal paths, absolute paths, invalid characters, reserved names, trailing spaces/dots, empty/percent-invalid names.
  - Size policy: below 10 MB, above warning threshold, above 50 MB blocked, `--allow-large` override.
- Automated integration tests:
  - Command handler tests with fake clipboard/notifier/file-system boundaries for copy and paste success, overwrite modes, cancellation, unreadable source, invalid destination, and no-write-on-failure.
  - Windows clipboard tests behind an explicit opt-in variable, preserving/restoring the user clipboard.
  - Registry tests behind an explicit opt-in variable, snapshotting/restoring FilePaste64 keys and verifying install/uninstall cleanup.
- Build and release checks:
  - `dotnet test`
  - `dotnet publish -c Release -r win-x64`
  - Verify NativeAOT output exists, runs `--help`/`--version`, has no AOT/trim warnings, and published `FilePaste64.exe` is no more than 8 MiB excluding PDB.
- Required real-usage validation:
  - Publish NativeAOT Release, run `FilePaste64.exe install --exe <published exe>`.
  - In File Explorer, right-click a real small binary file and choose “Copy File as Base64”.
  - In another folder, right-click background and choose “Paste Base64 as File”.
  - Confirm restored filename, byte length, and SHA-256 match the source.
  - Repeat with overwrite prompt: cancel once and verify no change, then accept and verify overwrite.
  - Try invalid clipboard text and confirm no file is written.
  - Run `FilePaste64.exe uninstall` and confirm Explorer verbs are gone.

## Assumptions
- v1 is Windows-only and `win-x64` only.
- Local Explorer workflow is the required real-usage test; RDP transfer is deferred.
- Message boxes are acceptable v1 notifications to keep the binary small and AOT-friendly.
- The app may use test-only NuGet packages, but the published runtime app must not depend on NuGet libraries.
