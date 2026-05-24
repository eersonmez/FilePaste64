using System.Globalization;

namespace FilePaste64;

public sealed class CommandApp
{
    public const string ProductName = "FilePaste64";
    public const string ProductVersion = "0.1.1";

    private readonly IClipboard _clipboard;
    private readonly IUserInterface _ui;
    private readonly IExplorerIntegration _explorerIntegration;
    private readonly TextWriter _output;
    private readonly TextWriter _error;

    public CommandApp(
        IClipboard clipboard,
        IUserInterface ui,
        IExplorerIntegration explorerIntegration,
        TextWriter output,
        TextWriter error)
    {
        _clipboard = clipboard;
        _ui = ui;
        _explorerIntegration = explorerIntegration;
        _output = output;
        _error = error;
    }

    public int Run(string[] args)
    {
        if (args.Length == 0)
        {
            WriteHelp(_error);
            return (int)ExitCode.Usage;
        }

        var command = args[0];
        if (IsHelp(command))
        {
            WriteHelp(_output);
            return (int)ExitCode.Success;
        }

        if (StringComparer.OrdinalIgnoreCase.Equals(command, "--version") ||
            StringComparer.OrdinalIgnoreCase.Equals(command, "-v"))
        {
            _output.WriteLine($"{ProductName} {ProductVersion}");
            return (int)ExitCode.Success;
        }

        if (StringComparer.OrdinalIgnoreCase.Equals(command, "copy"))
        {
            return RunCopy(args.AsSpan(1));
        }

        if (StringComparer.OrdinalIgnoreCase.Equals(command, "paste"))
        {
            return RunPaste(args.AsSpan(1));
        }

        if (StringComparer.OrdinalIgnoreCase.Equals(command, "install"))
        {
            return RunInstall(args.AsSpan(1));
        }

        if (StringComparer.OrdinalIgnoreCase.Equals(command, "uninstall"))
        {
            return RunUninstall(args.AsSpan(1));
        }

        return Usage($"Unknown command: {command}");
    }

    private int RunCopy(ReadOnlySpan<string> args)
    {
        string? filePath = null;
        var allowLarge = false;
        var noUi = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (StringComparer.OrdinalIgnoreCase.Equals(arg, "--allow-large"))
            {
                allowLarge = true;
            }
            else if (StringComparer.OrdinalIgnoreCase.Equals(arg, "--no-ui"))
            {
                noUi = true;
            }
            else if (IsHelp(arg))
            {
                WriteHelp(_output);
                return (int)ExitCode.Success;
            }
            else if (arg.StartsWith("-", StringComparison.Ordinal))
            {
                return Usage($"Unknown copy option: {arg}");
            }
            else if (filePath is null)
            {
                filePath = arg;
            }
            else
            {
                return Usage("Copy accepts exactly one file path.");
            }
        }

        if (filePath is null)
        {
            return Usage("Missing file path.");
        }

        FileInfo file;
        try
        {
            file = new FileInfo(filePath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Fail(ExitCode.FilePathError, $"Invalid file path: {ex.Message}", noUi);
        }

        if (!file.Exists)
        {
            return Fail(ExitCode.FilePathError, $"File does not exist: {filePath}", noUi);
        }

        FileStream stream;
        try
        {
            stream = file.OpenRead();
        }
        catch (Exception ex) when (IsIoFailure(ex))
        {
            return Fail(ExitCode.FilePathError, $"Could not read file: {ex.Message}", noUi);
        }

        string envelope;
        using (stream)
        {
            var fileLength = stream.Length;
            var sizeDecision = SizePolicy.Evaluate(fileLength, allowLarge);
            if (sizeDecision == SizeDecisionKind.Block)
            {
                return Fail(
                    ExitCode.FilePathError,
                    $"File is {FormatBytes(fileLength)}, which exceeds the {FormatBytes(SizePolicy.MaxBytes)} v1 limit. Use --allow-large to override.",
                    noUi);
            }

            if (sizeDecision == SizeDecisionKind.Warn)
            {
                var warning = $"File is {FormatBytes(fileLength)}. Large clipboard payloads may fail or slow remote clipboard sync. Continue?";
                if (noUi)
                {
                    _error.WriteLine("Warning: " + warning.Replace(" Continue?", string.Empty, StringComparison.Ordinal));
                }
                else if (!_ui.Confirm("Large File", warning))
                {
                    return Fail(ExitCode.OverwriteCancelled, "Copy cancelled.", noUi);
                }
            }

            try
            {
                envelope = EnvelopeCodec.Serialize(file.Name, stream);
            }
            catch (Exception ex) when (IsIoFailure(ex))
            {
                return Fail(ExitCode.FilePathError, $"Could not read file: {ex.Message}", noUi);
            }
        }

        if (!_clipboard.TrySetText(envelope, out var clipboardError))
        {
            return Fail(ExitCode.ClipboardError, "Clipboard write failed: " + clipboardError, noUi);
        }

        _ui.Info(
            "Copy Complete",
            $"Copied {file.Name} as FilePaste64 text ({envelope.Length.ToString("N0", CultureInfo.InvariantCulture)} characters).",
            !noUi);

        return (int)ExitCode.Success;
    }

    private int RunPaste(ReadOnlySpan<string> args)
    {
        string? folderPath = null;
        var overwriteMode = OverwriteMode.Ask;
        var noUi = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (StringComparer.OrdinalIgnoreCase.Equals(arg, "--no-ui"))
            {
                noUi = true;
            }
            else if (StringComparer.OrdinalIgnoreCase.Equals(arg, "--overwrite"))
            {
                if (i + 1 >= args.Length)
                {
                    return Usage("Missing value for --overwrite.");
                }

                if (!TryParseOverwrite(args[++i], out overwriteMode))
                {
                    return Usage("Invalid --overwrite value. Use ask, yes, or no.");
                }
            }
            else if (arg.StartsWith("--overwrite=", StringComparison.OrdinalIgnoreCase))
            {
                var value = arg["--overwrite=".Length..];
                if (!TryParseOverwrite(value, out overwriteMode))
                {
                    return Usage("Invalid --overwrite value. Use ask, yes, or no.");
                }
            }
            else if (IsHelp(arg))
            {
                WriteHelp(_output);
                return (int)ExitCode.Success;
            }
            else if (arg.StartsWith("-", StringComparison.Ordinal))
            {
                return Usage($"Unknown paste option: {arg}");
            }
            else if (folderPath is null)
            {
                folderPath = arg;
            }
            else
            {
                return Usage("Paste accepts exactly one destination folder path.");
            }
        }

        if (folderPath is null)
        {
            return Usage("Missing destination folder path.");
        }

        string destinationFolder;
        try
        {
            destinationFolder = Path.GetFullPath(folderPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Fail(ExitCode.FilePathError, $"Invalid destination folder: {ex.Message}", noUi);
        }

        if (!Directory.Exists(destinationFolder))
        {
            return Fail(ExitCode.FilePathError, $"Destination folder does not exist: {folderPath}", noUi);
        }

        if (!_clipboard.TryGetText(out var text, out var clipboardError))
        {
            return Fail(ExitCode.ClipboardError, "Clipboard read failed: " + clipboardError, noUi);
        }

        var read = EnvelopeCodec.TryDeserialize(text);
        if (!read.Success || read.Envelope is null)
        {
            var exitCode = read.FailureKind == EnvelopeFailureKind.Verification
                ? ExitCode.VerificationFailed
                : ExitCode.InvalidEnvelope;
            return Fail(exitCode, read.Error, noUi);
        }

        var outputName = FileNameSanitizer.Sanitize(read.Envelope.Name);
        string outputPath;
        try
        {
            outputPath = Path.GetFullPath(Path.Combine(destinationFolder, outputName));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Fail(ExitCode.FilePathError, $"Invalid output path: {ex.Message}", noUi);
        }

        if (!PathSafety.IsPathInsideDirectory(outputPath, destinationFolder))
        {
            return Fail(ExitCode.InvalidEnvelope, "Envelope filename resolved outside the destination folder.", noUi);
        }

        if (File.Exists(outputPath))
        {
            if (overwriteMode == OverwriteMode.No)
            {
                return Fail(ExitCode.OverwriteCancelled, $"File already exists: {outputPath}", noUi);
            }

            if (overwriteMode == OverwriteMode.Ask)
            {
                if (noUi)
                {
                    return Fail(ExitCode.OverwriteCancelled, "File exists. Use --overwrite yes to replace it in --no-ui mode.", noUi);
                }

                if (!_ui.Confirm("Replace File?", $"Replace existing file?\n\n{outputPath}"))
                {
                    return Fail(ExitCode.OverwriteCancelled, "Overwrite cancelled.", noUi);
                }
            }
        }

        var tempPath = Path.Combine(destinationFolder, ".filepaste64-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ".tmp");
        try
        {
            File.WriteAllBytes(tempPath, read.Envelope.Bytes);
            File.Move(tempPath, outputPath, overwrite: true);
        }
        catch (Exception ex) when (IsIoFailure(ex))
        {
            return Fail(ExitCode.FilePathError, $"Could not write output file: {ex.Message}", noUi);
        }
        finally
        {
            TryDeleteTemp(tempPath);
        }

        _ui.Info("Paste Complete", $"Restored {outputName} ({FormatBytes(read.Envelope.Bytes.Length)}).", !noUi);
        return (int)ExitCode.Success;
    }

    private int RunInstall(ReadOnlySpan<string> args)
    {
        string? exePath = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (StringComparer.OrdinalIgnoreCase.Equals(arg, "--exe"))
            {
                if (i + 1 >= args.Length)
                {
                    return Usage("Missing value for --exe.");
                }

                exePath = args[++i];
            }
            else if (arg.StartsWith("--exe=", StringComparison.OrdinalIgnoreCase))
            {
                exePath = arg["--exe=".Length..];
            }
            else if (IsHelp(arg))
            {
                WriteHelp(_output);
                return (int)ExitCode.Success;
            }
            else
            {
                return Usage($"Unknown install option: {arg}");
            }
        }

        exePath ??= Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return RegistryFail("Could not determine current executable path.");
        }

        var result = _explorerIntegration.Install(exePath);
        if (!result.Success)
        {
            return RegistryFail(result.Message);
        }

        _output.WriteLine(result.Message);
        return (int)ExitCode.Success;
    }

    private int RunUninstall(ReadOnlySpan<string> args)
    {
        foreach (var arg in args)
        {
            if (IsHelp(arg))
            {
                WriteHelp(_output);
                return (int)ExitCode.Success;
            }

            return Usage($"Unknown uninstall option: {arg}");
        }

        var result = _explorerIntegration.Uninstall();
        if (!result.Success)
        {
            return RegistryFail(result.Message);
        }

        _output.WriteLine(result.Message);
        return (int)ExitCode.Success;
    }

    private int RegistryFail(string message)
    {
        _error.WriteLine(message);
        return (int)ExitCode.RegistryError;
    }

    private int Usage(string message)
    {
        _error.WriteLine(message);
        _error.WriteLine();
        WriteHelp(_error);
        return (int)ExitCode.Usage;
    }

    private int Fail(ExitCode exitCode, string message, bool noUi)
    {
        _ui.Error(ProductName, message, !noUi);
        return (int)exitCode;
    }

    private static bool TryParseOverwrite(string value, out OverwriteMode mode)
    {
        if (StringComparer.OrdinalIgnoreCase.Equals(value, "ask"))
        {
            mode = OverwriteMode.Ask;
            return true;
        }

        if (StringComparer.OrdinalIgnoreCase.Equals(value, "yes"))
        {
            mode = OverwriteMode.Yes;
            return true;
        }

        if (StringComparer.OrdinalIgnoreCase.Equals(value, "no"))
        {
            mode = OverwriteMode.No;
            return true;
        }

        mode = OverwriteMode.Ask;
        return false;
    }

    private static bool IsHelp(string value) =>
        StringComparer.OrdinalIgnoreCase.Equals(value, "--help") ||
        StringComparer.OrdinalIgnoreCase.Equals(value, "-h") ||
        StringComparer.OrdinalIgnoreCase.Equals(value, "/?");

    private static bool IsIoFailure(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException or PathTooLongException;

    private static void TryDeleteTemp(string tempPath)
    {
        try
        {
            File.Delete(tempPath);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KiB", "MiB", "GiB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? bytes.ToString(CultureInfo.InvariantCulture) + " " + units[unit]
            : value.ToString("0.##", CultureInfo.InvariantCulture) + " " + units[unit];
    }

    private static void WriteHelp(TextWriter writer)
    {
        writer.WriteLine("FilePaste64 - transfer one file through a text clipboard envelope.");
        writer.WriteLine();
        writer.WriteLine("Usage:");
        writer.WriteLine("  FilePaste64.exe copy <file> [--allow-large] [--no-ui]");
        writer.WriteLine("  FilePaste64.exe paste <folder> [--overwrite ask|yes|no] [--no-ui]");
        writer.WriteLine("  FilePaste64.exe install [--exe <path>]");
        writer.WriteLine("  FilePaste64.exe uninstall");
        writer.WriteLine("  FilePaste64.exe --help");
        writer.WriteLine("  FilePaste64.exe --version");
    }

    private enum OverwriteMode
    {
        Ask,
        Yes,
        No
    }
}
