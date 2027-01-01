using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace WislandUI.Adapters.Desktop;

internal sealed record TaskWindow(nint Handle, string Title, string ProcessName, string Path);

internal static class WindowsTaskWindows
{
    internal static IReadOnlyList<TaskWindow> List()
    {
        List<TaskWindow> result = [];
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || GetWindow(window, 4) != 0 || (GetWindowLong(window, -20) & 0x80) != 0) return true;
            GetWindowThreadProcessId(window, out uint owner);
            if (owner == 0 || owner == Environment.ProcessId) return true;
            if (DwmGetWindowAttribute(window, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            var title = new StringBuilder(512);
            if (GetWindowText(window, title, title.Capacity) == 0) return true;
            var kind = new StringBuilder(128);
            GetClassName(window, kind, kind.Capacity);
            if (kind.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;
            try
            {
                using var process = Process.GetProcessById((int)owner);
                string path = "";
                try { path = process.MainModule?.FileName ?? ""; }
                catch (System.ComponentModel.Win32Exception) { }
                result.Add(new TaskWindow(window, title.ToString(), process.ProcessName, path));
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
            return true;
        }, 0);
        return result;
    }
    internal static void Activate(nint window)
    {
        if (!IsWindow(window)) return;
        if (IsIconic(window)) ShowWindowAsync(window, 9);
        if (!SetForegroundWindow(window)) FlashWindow(window, true);
    }
    internal static void Open(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose(); }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }
    internal static void ShellShortcut(byte key)
    {
        keybd_event(0x5B, 0, 0, 0); keybd_event(key, 0, 0, 0);
        keybd_event(key, 0, 2, 0); keybd_event(0x5B, 0, 2, 0);
    }
    private delegate bool EnumProc(nint window, nint parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, nint parameter);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint command);
    [DllImport("user32.dll")] private static extern int GetWindowLong(nint window, int index);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint owner);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint window, StringBuilder text, int count);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder text, int count);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out int value, int size);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] private static extern bool FlashWindow(nint window, bool invert);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
}
