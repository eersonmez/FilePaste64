using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace FilePaste64;

public interface IExplorerIntegration
{
    ExplorerIntegrationResult Install(string exePath);

    ExplorerIntegrationResult Uninstall();
}

public sealed record ExplorerIntegrationResult(bool Success, string Message)
{
    public static ExplorerIntegrationResult Ok(string message) => new(true, message);

    public static ExplorerIntegrationResult Fail(string message) => new(false, message);
}

public sealed class ExplorerRegistryInstaller : IExplorerIntegration
{
    public const string CopyKeyPath = @"Software\Classes\*\shell\FilePaste64.Copy";
    public const string PasteDirectoryKeyPath = @"Software\Classes\Directory\shell\FilePaste64.Paste";
    public const string PasteBackgroundKeyPath = @"Software\Classes\Directory\Background\shell\FilePaste64.Paste";

    private static readonly string[] OwnedKeys =
    [
        CopyKeyPath,
        PasteDirectoryKeyPath,
        PasteBackgroundKeyPath
    ];

    public ExplorerIntegrationResult Install(string exePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(exePath))
            {
                return ExplorerIntegrationResult.Fail("Executable path is required.");
            }

            var fullExePath = Path.GetFullPath(exePath);
            if (!File.Exists(fullExePath))
            {
                return ExplorerIntegrationResult.Fail("Executable does not exist: " + fullExePath);
            }

            if (!fullExePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                return ExplorerIntegrationResult.Fail("Executable path must point to a .exe file.");
            }

            WriteVerb(CopyKeyPath, "Copy File as Base64", fullExePath, Quote(fullExePath) + " copy \"%1\"", multiSelectSingle: true);
            WriteVerb(PasteDirectoryKeyPath, "Paste Base64 as File", fullExePath, Quote(fullExePath) + " paste \"%1\"", multiSelectSingle: false);
            WriteVerb(PasteBackgroundKeyPath, "Paste Base64 as File", fullExePath, Quote(fullExePath) + " paste \"%V\"", multiSelectSingle: false);
            NotifyShellAssociationChanged();

            return ExplorerIntegrationResult.Ok("Installed FilePaste64 Explorer context-menu entries for the current user.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
        {
            return ExplorerIntegrationResult.Fail("Explorer integration install failed: " + ex.Message);
        }
    }

    public ExplorerIntegrationResult Uninstall()
    {
        try
        {
            foreach (var keyPath in OwnedKeys)
            {
                Registry.CurrentUser.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
            }

            NotifyShellAssociationChanged();
            return ExplorerIntegrationResult.Ok("Removed FilePaste64 Explorer context-menu entries for the current user.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
        {
            return ExplorerIntegrationResult.Fail("Explorer integration uninstall failed: " + ex.Message);
        }
    }

    private static void WriteVerb(string keyPath, string menuText, string iconPath, string command, bool multiSelectSingle)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
        if (key is null)
        {
            throw new IOException("Could not create registry key: " + keyPath);
        }

        key.SetValue(null, menuText, RegistryValueKind.String);
        key.SetValue("Icon", iconPath, RegistryValueKind.String);
        if (multiSelectSingle)
        {
            key.SetValue("MultiSelectModel", "Single", RegistryValueKind.String);
        }

        using var commandKey = key.CreateSubKey("command", writable: true);
        if (commandKey is null)
        {
            throw new IOException("Could not create command registry key: " + keyPath);
        }

        commandKey.SetValue(null, command, RegistryValueKind.String);
    }

    private static string Quote(string path) => "\"" + path + "\"";

    private static void NotifyShellAssociationChanged()
    {
        try
        {
            SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
        }
        catch (DllNotFoundException)
        {
        }
        catch (EntryPointNotFoundException)
        {
        }
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
}
