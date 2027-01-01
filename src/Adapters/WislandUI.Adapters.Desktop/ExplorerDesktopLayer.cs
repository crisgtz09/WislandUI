using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WislandUI.Adapters.Desktop;

public sealed class ExplorerDesktopLayer
{
    private const uint DesktopLayerMessage = 0x052C;
    private readonly IntPtr parent;
    private readonly IntPtr insertAfter;
    private readonly IntPtr iconAnchor;

    private ExplorerDesktopLayer(IntPtr parent, IntPtr insertAfter, IntPtr iconAnchor = default)
    {
        this.parent = parent;
        this.insertAfter = insertAfter;
        this.iconAnchor = iconAnchor;
    }

    public IntPtr Parent => parent;

    public static ExplorerDesktopLayer Find(bool cleanDesktop = false)
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
        {
            throw new InvalidOperationException("Explorer desktop is not available.");
        }

        var layer = cleanDesktop ? DiscoverCleanLayer() ?? Discover(progman) : Discover(progman);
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

    private static ExplorerDesktopLayer? DiscoverCleanLayer()
    {
        var shell = GetShellWindow();
        if (shell == IntPtr.Zero) return null;
        GetWindowThreadProcessId(shell, out uint owner);
        var root = IntPtr.Zero;
        while ((root = FindWindowEx(IntPtr.Zero, root, null, null)) != IntPtr.Zero)
        {
            GetWindowThreadProcessId(root, out uint process);
            if (process != owner || !IsWindowVisible(root)) continue;
            var view = FindWindowEx(root, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (view == IntPtr.Zero) continue;
            var list = FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
            if (list != IntPtr.Zero && !IsWindowVisible(list))
                return new ExplorerDesktopLayer(root, IntPtr.Zero, view);
        }
        return null;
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

        if (iconAnchor != IntPtr.Zero && IsBelow(window, iconAnchor))
        {
            if (!SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        else if (insertAfter != IntPtr.Zero && !IsBelow(window, insertAfter))
        {
            if (!SetWindowPos(window, insertAfter, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
    }

    private static bool IsBelow(IntPtr window, IntPtr anchor)
    {
        for (var previous = GetWindow(window, 3); previous != IntPtr.Zero; previous = GetWindow(previous, 3))
            if (previous == anchor) return true;
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint(int x, int y)
    {
        public int X = x;
        public int Y = y;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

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
}

