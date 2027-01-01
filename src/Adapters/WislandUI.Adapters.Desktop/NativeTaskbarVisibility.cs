using System.Runtime.InteropServices;
using System.Text;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

internal static class NativeTaskbarVisibility
{
    internal static bool CoversBottomEdge(DisplayInfo display)
    {
        var bounds = display.Bounds;
        int inset = Math.Min(bounds.Height, Math.Max(4, (int)Math.Round(8 * display.Scale)));
        int y = bounds.Y + bounds.Height - inset;
        return IsTaskbarAt(new Point(bounds.X + bounds.Width / 4, y)) ||
               IsTaskbarAt(new Point(bounds.X + bounds.Width * 3 / 4, y));
    }

    private static bool IsTaskbarAt(Point point)
    {
        var root = GetAncestor(WindowFromPoint(point), 2);
        if (root == 0) return false;
        var name = new StringBuilder(64);
        return GetClassName(root, name, name.Capacity) != 0 &&
            name.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }

    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, StringBuilder name, int capacity);
}
