using System.Runtime.InteropServices;

namespace FilePaste64;

internal static class ConsoleConnector
{
    private const uint AttachParentProcess = 0xFFFFFFFF;

    public static void AttachToParentIfAvailable()
    {
        // WinExe avoids Explorer console popups; attach only when a real parent console exists.
        AttachConsole(AttachParentProcess);

        try
        {
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
        }
        catch (IOException)
        {
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachConsole(uint dwProcessId);
}
