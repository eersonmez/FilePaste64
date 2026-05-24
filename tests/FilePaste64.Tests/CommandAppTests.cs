namespace FilePaste64.Tests;

public sealed class CommandAppTests
{
    [Fact]
    public void Copy_WritesEnvelopeToClipboard()
    {
        using var temp = TempDirectory.Create();
        var source = Path.Combine(temp.Path, "source.bin");
        File.WriteAllBytes(source, [0, 1, 2, 3]);
        var clipboard = new FakeClipboard();
        var app = CreateApp(clipboard, new FakeUserInterface());

        var exitCode = app.Run(["copy", source, "--no-ui"]);

        Assert.Equal((int)ExitCode.Success, exitCode);
        var envelope = EnvelopeCodec.TryDeserialize(clipboard.Text);
        Assert.True(envelope.Success, envelope.Error);
        Assert.Equal("source.bin", envelope.Envelope!.Name);
        Assert.Equal([0, 1, 2, 3], envelope.Envelope.Bytes);
    }

    [Fact]
    public void Copy_BlocksOversizedFileBeforeReading()
    {
        using var temp = TempDirectory.Create();
        var source = Path.Combine(temp.Path, "large.bin");
        using (var stream = File.Create(source))
        {
            stream.SetLength(SizePolicy.MaxBytes + 1);
        }

        var clipboard = new FakeClipboard();
        var app = CreateApp(clipboard, new FakeUserInterface());

        var exitCode = app.Run(["copy", source, "--no-ui"]);

        Assert.Equal((int)ExitCode.FilePathError, exitCode);
        Assert.Equal(string.Empty, clipboard.Text);
    }

    [Fact]
    public void Paste_RestoresFileFromClipboardEnvelope()
    {
        using var temp = TempDirectory.Create();
        var destination = Path.Combine(temp.Path, "out");
        Directory.CreateDirectory(destination);
        var clipboard = new FakeClipboard { Text = EnvelopeCodec.Serialize("restored.bin", [10, 20, 30]) };
        var app = CreateApp(clipboard, new FakeUserInterface());

        var exitCode = app.Run(["paste", destination, "--no-ui"]);

        Assert.Equal((int)ExitCode.Success, exitCode);
        Assert.Equal([10, 20, 30], File.ReadAllBytes(Path.Combine(destination, "restored.bin")));
    }

    [Fact]
    public void Paste_SanitizesEnvelopeFilename()
    {
        using var temp = TempDirectory.Create();
        var destination = Path.Combine(temp.Path, "out");
        Directory.CreateDirectory(destination);
        var clipboard = new FakeClipboard { Text = EnvelopeCodec.Serialize(@"..\unsafe:name.bin", [1]) };
        var app = CreateApp(clipboard, new FakeUserInterface());

        var exitCode = app.Run(["paste", destination, "--no-ui"]);

        Assert.Equal((int)ExitCode.Success, exitCode);
        Assert.True(File.Exists(Path.Combine(destination, "unsafe_name.bin")));
        Assert.Empty(Directory.GetFiles(temp.Path, "unsafe:name.bin", SearchOption.TopDirectoryOnly));
    }

    [Fact]
    public void Paste_InvalidEnvelopeDoesNotWriteFile()
    {
        using var temp = TempDirectory.Create();
        var destination = Path.Combine(temp.Path, "out");
        Directory.CreateDirectory(destination);
        var clipboard = new FakeClipboard { Text = "plain text" };
        var app = CreateApp(clipboard, new FakeUserInterface());

        var exitCode = app.Run(["paste", destination, "--no-ui"]);

        Assert.Equal((int)ExitCode.InvalidEnvelope, exitCode);
        Assert.Empty(Directory.GetFiles(destination));
    }

    [Fact]
    public void Paste_VerificationFailureDoesNotWriteFile()
    {
        using var temp = TempDirectory.Create();
        var destination = Path.Combine(temp.Path, "out");
        Directory.CreateDirectory(destination);
        var text = EnvelopeCodec.Serialize("bad.bin", [1, 2, 3]).Replace("size=3", "size=4", StringComparison.Ordinal);
        var clipboard = new FakeClipboard { Text = text };
        var app = CreateApp(clipboard, new FakeUserInterface());

        var exitCode = app.Run(["paste", destination, "--no-ui"]);

        Assert.Equal((int)ExitCode.VerificationFailed, exitCode);
        Assert.Empty(Directory.GetFiles(destination));
    }

    [Fact]
    public void Paste_OverwriteNoLeavesExistingFile()
    {
        using var temp = TempDirectory.Create();
        var destination = Path.Combine(temp.Path, "out");
        Directory.CreateDirectory(destination);
        var output = Path.Combine(destination, "same.bin");
        File.WriteAllBytes(output, [9]);
        var clipboard = new FakeClipboard { Text = EnvelopeCodec.Serialize("same.bin", [1, 2, 3]) };
        var app = CreateApp(clipboard, new FakeUserInterface());

        var exitCode = app.Run(["paste", destination, "--overwrite", "no", "--no-ui"]);

        Assert.Equal((int)ExitCode.OverwriteCancelled, exitCode);
        Assert.Equal([9], File.ReadAllBytes(output));
    }

    [Fact]
    public void Paste_OverwriteAskCancelLeavesExistingFile()
    {
        using var temp = TempDirectory.Create();
        var destination = Path.Combine(temp.Path, "out");
        Directory.CreateDirectory(destination);
        var output = Path.Combine(destination, "same.bin");
        File.WriteAllBytes(output, [9]);
        var clipboard = new FakeClipboard { Text = EnvelopeCodec.Serialize("same.bin", [1, 2, 3]) };
        var ui = new FakeUserInterface { ConfirmResult = false };
        var app = CreateApp(clipboard, ui);

        var exitCode = app.Run(["paste", destination]);

        Assert.Equal((int)ExitCode.OverwriteCancelled, exitCode);
        Assert.Equal([9], File.ReadAllBytes(output));
        Assert.Equal(1, ui.ConfirmCalls);
    }

    [Fact]
    public void Paste_OverwriteYesReplacesExistingFile()
    {
        using var temp = TempDirectory.Create();
        var destination = Path.Combine(temp.Path, "out");
        Directory.CreateDirectory(destination);
        var output = Path.Combine(destination, "same.bin");
        File.WriteAllBytes(output, [9]);
        var clipboard = new FakeClipboard { Text = EnvelopeCodec.Serialize("same.bin", [1, 2, 3]) };
        var app = CreateApp(clipboard, new FakeUserInterface());

        var exitCode = app.Run(["paste", destination, "--overwrite=yes", "--no-ui"]);

        Assert.Equal((int)ExitCode.Success, exitCode);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(output));
    }

    [Fact]
    public void Install_DelegatesToExplorerIntegration()
    {
        using var temp = TempDirectory.Create();
        var exe = Path.Combine(temp.Path, "FilePaste64.exe");
        File.WriteAllText(exe, "fake");
        var integration = new FakeExplorerIntegration();
        var app = CreateApp(new FakeClipboard(), new FakeUserInterface(), integration);

        var exitCode = app.Run(["install", "--exe", exe]);

        Assert.Equal((int)ExitCode.Success, exitCode);
        Assert.Equal(Path.GetFullPath(exe), integration.InstalledPath);
    }

    [Fact]
    public void Uninstall_DelegatesToExplorerIntegration()
    {
        var integration = new FakeExplorerIntegration();
        var app = CreateApp(new FakeClipboard(), new FakeUserInterface(), integration);

        var exitCode = app.Run(["uninstall"]);

        Assert.Equal((int)ExitCode.Success, exitCode);
        Assert.True(integration.Uninstalled);
    }

    private static CommandApp CreateApp(
        FakeClipboard clipboard,
        FakeUserInterface ui,
        IExplorerIntegration? integration = null)
    {
        return new CommandApp(
            clipboard,
            ui,
            integration ?? new FakeExplorerIntegration(),
            new StringWriter(),
            new StringWriter());
    }

    private sealed class FakeClipboard : IClipboard
    {
        public string Text { get; set; } = string.Empty;

        public bool TrySetText(string text, out string error)
        {
            Text = text;
            error = string.Empty;
            return true;
        }

        public bool TryGetText(out string text, out string error)
        {
            text = Text;
            error = string.Empty;
            return true;
        }
    }

    private sealed class FakeUserInterface : IUserInterface
    {
        public bool ConfirmResult { get; init; }

        public int ConfirmCalls { get; private set; }

        public void Info(string title, string message, bool showUi)
        {
        }

        public void Error(string title, string message, bool showUi)
        {
        }

        public bool Confirm(string title, string message)
        {
            ConfirmCalls++;
            return ConfirmResult;
        }
    }

    private sealed class FakeExplorerIntegration : IExplorerIntegration
    {
        public string? InstalledPath { get; private set; }

        public bool Uninstalled { get; private set; }

        public ExplorerIntegrationResult Install(string exePath)
        {
            InstalledPath = Path.GetFullPath(exePath);
            return ExplorerIntegrationResult.Ok("installed");
        }

        public ExplorerIntegrationResult Uninstall()
        {
            Uninstalled = true;
            return ExplorerIntegrationResult.Ok("uninstalled");
        }
    }

    private sealed class TempDirectory : IDisposable
    {
        private TempDirectory(string path)
        {
            Path = path;
        }

        public string Path { get; }

        public static TempDirectory Create()
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "FilePaste64.Tests." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return new TempDirectory(path);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
