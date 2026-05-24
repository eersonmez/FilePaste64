using Microsoft.Win32;

namespace FilePaste64.Tests;

public sealed class WindowsIntegrationOptInTests
{
    private const string OptInVariable = "FILEPASTE64_RUN_WINDOWS_INTEGRATION_TESTS";

    [Fact]
    public void WindowsClipboard_RoundTripsUnicodeText_WhenOptedIn()
    {
        if (!IsOptedIn())
        {
            return;
        }

        var clipboard = new WindowsClipboard();
        clipboard.TryGetText(out var originalText, out _);

        try
        {
            Assert.True(clipboard.TrySetText("FilePaste64 clipboard test resume", out var setError), setError);
            Assert.True(clipboard.TryGetText(out var text, out var getError), getError);
            Assert.Equal("FilePaste64 clipboard test resume", text);
        }
        finally
        {
            clipboard.TrySetText(originalText, out _);
        }
    }

    [Fact]
    public void ExplorerRegistryInstaller_InstallsAndUninstallsOwnedKeys_WhenOptedIn()
    {
        if (!IsOptedIn())
        {
            return;
        }

        var snapshots = RegistrySnapshot.CaptureOwnedKeys();
        var installer = new ExplorerRegistryInstaller();
        var exePath = Environment.ProcessPath ?? throw new InvalidOperationException("Missing process path.");

        try
        {
            var install = installer.Install(exePath);
            Assert.True(install.Success, install.Message);
            AssertCommandContains(ExplorerRegistryInstaller.CopyKeyPath, " copy \"%1\"");
            AssertCommandContains(ExplorerRegistryInstaller.PasteDirectoryKeyPath, " paste \"%1\"");
            AssertCommandContains(ExplorerRegistryInstaller.PasteBackgroundKeyPath, " paste \"%V\"");

            var uninstall = installer.Uninstall();
            Assert.True(uninstall.Success, uninstall.Message);
            Assert.Null(Registry.CurrentUser.OpenSubKey(ExplorerRegistryInstaller.CopyKeyPath));
            Assert.Null(Registry.CurrentUser.OpenSubKey(ExplorerRegistryInstaller.PasteDirectoryKeyPath));
            Assert.Null(Registry.CurrentUser.OpenSubKey(ExplorerRegistryInstaller.PasteBackgroundKeyPath));
        }
        finally
        {
            installer.Uninstall();
            snapshots.Restore();
        }
    }

    private static bool IsOptedIn() =>
        string.Equals(Environment.GetEnvironmentVariable(OptInVariable), "1", StringComparison.Ordinal);

    private static void AssertCommandContains(string keyPath, string expected)
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath + "\\command");
        Assert.NotNull(key);
        var command = Assert.IsType<string>(key.GetValue(null));
        Assert.Contains(expected, command, StringComparison.Ordinal);
    }

    private sealed class RegistrySnapshot
    {
        private readonly Dictionary<string, Node?> _nodes;

        private RegistrySnapshot(Dictionary<string, Node?> nodes)
        {
            _nodes = nodes;
        }

        public static RegistrySnapshot CaptureOwnedKeys()
        {
            var nodes = new Dictionary<string, Node?>
            {
                [ExplorerRegistryInstaller.CopyKeyPath] = Capture(ExplorerRegistryInstaller.CopyKeyPath),
                [ExplorerRegistryInstaller.PasteDirectoryKeyPath] = Capture(ExplorerRegistryInstaller.PasteDirectoryKeyPath),
                [ExplorerRegistryInstaller.PasteBackgroundKeyPath] = Capture(ExplorerRegistryInstaller.PasteBackgroundKeyPath)
            };

            return new RegistrySnapshot(nodes);
        }

        public void Restore()
        {
            foreach (var keyPath in _nodes.Keys)
            {
                Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
            }

            foreach (var pair in _nodes)
            {
                pair.Value?.Restore(pair.Key);
            }
        }

        private static Node? Capture(string keyPath)
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath);
            return key is null ? null : Node.Capture(key);
        }
    }

    private sealed class Node
    {
        private readonly Dictionary<string, RegistryValue> _values = [];
        private readonly Dictionary<string, Node> _subKeys = [];

        public static Node Capture(RegistryKey key)
        {
            var node = new Node();
            foreach (var valueName in key.GetValueNames())
            {
                node._values[valueName] = new RegistryValue(
                    key.GetValue(valueName),
                    key.GetValueKind(valueName));
            }

            foreach (var subKeyName in key.GetSubKeyNames())
            {
                using var subKey = key.OpenSubKey(subKeyName);
                if (subKey is not null)
                {
                    node._subKeys[subKeyName] = Capture(subKey);
                }
            }

            return node;
        }

        public void Restore(string keyPath)
        {
            using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
            if (key is null)
            {
                return;
            }

            foreach (var pair in _values)
            {
                key.SetValue(pair.Key, pair.Value.Value ?? string.Empty, pair.Value.Kind);
            }

            foreach (var pair in _subKeys)
            {
                pair.Value.Restore(keyPath + "\\" + pair.Key);
            }
        }
    }

    private sealed record RegistryValue(object? Value, RegistryValueKind Kind);
}
