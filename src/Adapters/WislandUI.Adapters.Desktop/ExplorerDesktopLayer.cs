using System.ComponentModel;
using System.Runtime.InteropServices;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

public sealed class ExplorerDesktopLayer
{
    private const uint DesktopLayerMessage = 0x052C;
    private readonly IntPtr parent;
    private readonly IntPtr insertAfter;

    private ExplorerDesktopLayer(IntPtr parent, IntPtr insertAfter)
    {
        this.parent = parent;
        this.insertAfter = insertAfter;
    }

    public IntPtr Parent => parent;

    public static ExplorerDesktopLayer Find()
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
        {
            throw new InvalidOperationException("Explorer desktop is not available.");
        }

        var layer = Discover(progman);
        if (layer is not null)
        {
            return layer;
        }

        SendMessageTimeout(progman, DesktopLayerMessage, new IntPtr(0xD), new IntPtr(1), 2, 1000, out _);
        layer = Discover(progman);
        if (layer is not null)
        {
            return layer;
        }

        SendMessageTimeout(progman, DesktopLayerMessage, IntPtr.Zero, IntPtr.Zero, 2, 1000, out _);
        for (int attempt = 0; attempt < 10; attempt++)
        {
            layer = Discover(progman);
            if (layer is not null)
            {
                return layer;
            }
            Thread.Sleep(100);
        }

        throw new InvalidOperationException("A safe desktop layer below Explorer icons was not found.");
    }

    private static ExplorerDesktopLayer? Discover(IntPtr progman)
    {
        var icons = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        var wallpaper = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        if (icons != IntPtr.Zero && wallpaper != IntPtr.Zero)
        {
            return new ExplorerDesktopLayer(progman, icons);
        }

        var worker = IntPtr.Zero;
        var next = IntPtr.Zero;
        while ((next = FindWindowEx(IntPtr.Zero, next, null, null)) != IntPtr.Zero)
        {
            if (FindWindowEx(next, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero)
            {
                continue;
            }

            worker = FindWindowEx(IntPtr.Zero, next, "WorkerW", null);
            if (worker != IntPtr.Zero && FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero &&
                IsWindowVisible(worker))
            {
                return new ExplorerDesktopLayer(worker, IntPtr.Zero);
            }
        }

        return null;
    }

    public Point ToClient(int screenX, int screenY)
    {
        var point = new NativePoint(screenX, screenY);
        if (!ScreenToClient(parent, ref point))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        return new Point(point.X, point.Y);
    }

    public void Show(IntPtr window, Point position, Size size)
    {
        if (GetParent(window) != parent ||
            !SetWindowPos(window, insertAfter, position.X, position.Y, size.Width, size.Height, 0x0010 | 0x0040))
        {
            throw new InvalidOperationException("Unable to position the desktop widget.");
        }
    }

    public void MaintainOrder(IntPtr window)
    {
        if (GetParent(window) != parent)
        {
            throw new InvalidOperationException("The Explorer desktop layer was lost.");
        }

        if (insertAfter != IntPtr.Zero && GetWindow(window, 3) != insertAfter)
        {
            if (!SetWindowPos(window, insertAfter, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
    }

    public static double GetScale(DisplayInfo display)
    {
        var center = new NativePoint(display.WorkArea.X + display.WorkArea.Width / 2,
            display.WorkArea.Y + display.WorkArea.Height / 2);
        var monitor = MonitorFromPoint(center, 2);
        return monitor != IntPtr.Zero && GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 && dpi > 0
            ? dpi / 96.0
            : 1.0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint(int x, int y)
    {
        public int X = x;
        public int Y = y;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? windowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? className, string? windowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, IntPtr lParam,
        uint flags, uint timeout, out IntPtr result);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(IntPtr window, ref NativePoint point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint x, out uint y);
}
