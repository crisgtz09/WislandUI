using System.Runtime.InteropServices;

namespace WislandUI.Adapters.Windows.Desktop;

public static class WindowsWindowMetrics
{
    public static double GetScale(IntPtr windowHandle)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Window DPI requires Windows.");
        }

        if (windowHandle == IntPtr.Zero)
        {
            throw new ArgumentException("A valid window handle is required.", nameof(windowHandle));
        }

        uint dpi = GetDpiForWindow(windowHandle);
        return dpi == 0
            ? throw new InvalidOperationException("Unable to read the window DPI.")
            : dpi / 96.0;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(IntPtr windowHandle);
}
