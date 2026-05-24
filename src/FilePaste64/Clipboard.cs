using System.Runtime.InteropServices;
using System.Text;

namespace FilePaste64;

public interface IClipboard
{
    bool TrySetText(string text, out string error);

    bool TryGetText(out string text, out string error);
}

public sealed class WindowsClipboard : IClipboard
{
    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    public bool TrySetText(string text, out string error)
    {
        ArgumentNullException.ThrowIfNull(text);

        var bytes = new byte[checked(Encoding.Unicode.GetByteCount(text) + sizeof(char))];
        Encoding.Unicode.GetBytes(text, 0, text.Length, bytes, 0);
        var handle = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)bytes.Length);
        if (handle == IntPtr.Zero)
        {
            error = "GlobalAlloc failed: " + Marshal.GetLastWin32Error();
            return false;
        }

        var locked = false;
        var opened = false;
        try
        {
            var pointer = GlobalLock(handle);
            if (pointer == IntPtr.Zero)
            {
                error = "GlobalLock failed: " + Marshal.GetLastWin32Error();
                return false;
            }

            locked = true;
            Marshal.Copy(bytes, 0, pointer, bytes.Length);
            GlobalUnlock(handle);
            locked = false;

            if (!OpenClipboardWithRetry(out error))
            {
                return false;
            }

            opened = true;
            if (!EmptyClipboard())
            {
                error = "EmptyClipboard failed: " + Marshal.GetLastWin32Error();
                return false;
            }

            if (SetClipboardData(CF_UNICODETEXT, handle) == IntPtr.Zero)
            {
                error = "SetClipboardData failed: " + Marshal.GetLastWin32Error();
                return false;
            }

            handle = IntPtr.Zero;
            error = string.Empty;
            return true;
        }
        finally
        {
            if (locked)
            {
                GlobalUnlock(handle);
            }

            if (opened)
            {
                CloseClipboard();
            }

            if (handle != IntPtr.Zero)
            {
                GlobalFree(handle);
            }
        }
    }

    public bool TryGetText(out string text, out string error)
    {
        text = string.Empty;
        if (!OpenClipboardWithRetry(out error))
        {
            return false;
        }

        var lockedHandle = IntPtr.Zero;
        try
        {
            if (!IsClipboardFormatAvailable(CF_UNICODETEXT))
            {
                error = "Clipboard does not contain Unicode text.";
                return false;
            }

            var handle = GetClipboardData(CF_UNICODETEXT);
            if (handle == IntPtr.Zero)
            {
                error = "GetClipboardData failed: " + Marshal.GetLastWin32Error();
                return false;
            }

            var pointer = GlobalLock(handle);
            if (pointer == IntPtr.Zero)
            {
                error = "GlobalLock failed: " + Marshal.GetLastWin32Error();
                return false;
            }

            lockedHandle = handle;
            text = Marshal.PtrToStringUni(pointer) ?? string.Empty;
            error = string.Empty;
            return true;
        }
        finally
        {
            if (lockedHandle != IntPtr.Zero)
            {
                GlobalUnlock(lockedHandle);
            }

            CloseClipboard();
        }
    }

    private static bool OpenClipboardWithRetry(out string error)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (OpenClipboard(IntPtr.Zero))
            {
                error = string.Empty;
                return true;
            }

            Thread.Sleep(25);
        }

        error = "OpenClipboard failed: " + Marshal.GetLastWin32Error();
        return false;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);
}
