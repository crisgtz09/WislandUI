using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using WislandUI.Application.Ports.Outbound;

namespace WislandUI.Adapters.Desktop;

public sealed class CleanDesktopSession : ICleanDesktopSession
{
    public const string WatchdogArgument = "--icon-restore-watchdog";
    private IntPtr target;
    private uint explorer;
    private Process? watchdog;
    private EventWaitHandle? cancel;

    public bool Enabled => target != IntPtr.Zero;

    public bool TryEnable()
    {
        if (Enabled) return true;
        var view = FindIconView(out uint owner);
        string? executable = Environment.ProcessPath;
        if (view == IntPtr.Zero || !IsWindowVisible(view) || string.IsNullOrEmpty(executable)) return false;

        string nonce = Guid.NewGuid().ToString("N");
        Process? child = null;
        EventWaitHandle? cancelEvent = null;
        try
        {
            using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(nonce, "Ready"));
            cancelEvent = new EventWaitHandle(false, EventResetMode.ManualReset, EventName(nonce, "Cancel"));
            using var parent = Process.GetCurrentProcess();
            var start = new ProcessStartInfo(executable) { UseShellExecute = false };
            start.ArgumentList.Add(WatchdogArgument);
            start.ArgumentList.Add(parent.Id.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(parent.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(view.ToInt64().ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(owner.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(nonce);
            child = Process.Start(start);
            if (child is null || !ready.WaitOne(TimeSpan.FromSeconds(8)) || child.HasExited ||
                !IsCurrentView(view, owner) || !IsWindowVisible(view)) return false;

            if (!ShowWindowAsync(view, 0) || !WaitVisibility(view, false))
            {
                if (IsCurrentView(view, owner)) ShowWindowAsync(view, 8);
                Restore(view, owner);
                return false;
            }

            target = view;
            explorer = owner;
            watchdog = child;
            cancel = cancelEvent;
            child = null;
            cancelEvent = null;
            return true;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException
            or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;
        }
        finally
        {
            cancelEvent?.Set();
            cancelEvent?.Dispose();
            child?.Dispose();
        }
    }

    public bool TryDisable()
    {
        if (!Enabled) return true;
        if (!Restore(target, explorer)) return false;
        ReleaseWatchdog();
        return true;
    }

    public void Refresh()
    {
        if (!Enabled) return;
        if (!IsCurrentView(target, explorer) || IsWindowVisible(target))
        {
            ReleaseWatchdog();
            return;
        }
        if (watchdog is null || watchdog.HasExited) TryDisable();
    }

    public void Dispose()
    {
        if (!TryDisable())
        {
            watchdog?.Dispose();
            cancel?.Dispose();
        }
    }

    private void ReleaseWatchdog()
    {
        cancel?.Set();
        cancel?.Dispose();
        cancel = null;
        watchdog?.Dispose();
        watchdog = null;
        target = IntPtr.Zero;
        explorer = 0;
    }

    public static void RunWatchdog(string[] args)
    {
        if (args.Length != 7 || args[1] != WatchdogArgument ||
            !int.TryParse(args[2], out int parentId) || !long.TryParse(args[3], out long parentStarted) ||
            !long.TryParse(args[4], out long window) || !uint.TryParse(args[5], out uint owner) ||
            !Guid.TryParseExact(args[6], "N", out _)) return;
        var target = new IntPtr(window);
        IntPtr parentHandle = IntPtr.Zero;
        try
        {
            using var parent = Process.GetProcessById(parentId);
            if (parent.StartTime.ToUniversalTime().Ticks != parentStarted || !IsCurrentView(target, owner)) return;
            using var ready = EventWaitHandle.OpenExisting(EventName(args[6], "Ready"));
            using var cancel = EventWaitHandle.OpenExisting(EventName(args[6], "Cancel"));
            parentHandle = OpenProcess(0x00100000, false, parentId);
            if (parentHandle == IntPtr.Zero) return;
            ready.Set();
            var handles = new[] { cancel.SafeWaitHandle.DangerousGetHandle(), parentHandle };
            if (WaitForMultipleObjects(2, handles, false, uint.MaxValue) == 1)
                Restore(target, owner);
        }
        catch (Exception error) when (error is ArgumentException or System.ComponentModel.Win32Exception
            or UnauthorizedAccessException or WaitHandleCannotBeOpenedException or InvalidOperationException) { }
        finally { if (parentHandle != IntPtr.Zero) CloseHandle(parentHandle); }
    }

    private static string EventName(string nonce, string suffix) => $"Local\\WislandUI.IconRestore.{nonce}.{suffix}";

    private static bool Restore(IntPtr window, uint owner)
    {
        if (!IsCurrentView(window, owner) || IsWindowVisible(window)) return true;
        return ShowWindowAsync(window, 8) && WaitVisibility(window, true);
    }

    private static bool WaitVisibility(IntPtr window, bool visible)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            if (IsWindowVisible(window) == visible) return true;
            Thread.Sleep(25);
        }
        return false;
    }

    private static bool IsCurrentView(IntPtr window, uint owner) =>
        window != IntPtr.Zero && FindIconView(out uint current) == window && current == owner;

    private static IntPtr FindIconView(out uint owner)
    {
        owner = 0;
        var shell = GetShellWindow();
        if (shell == IntPtr.Zero) return IntPtr.Zero;
        GetWindowThreadProcessId(shell, out uint shellOwner);
        var window = IntPtr.Zero;
        while ((window = FindWindowEx(IntPtr.Zero, window, null, null)) != IntPtr.Zero)
        {
            GetWindowThreadProcessId(window, out uint process);
            if (process != shellOwner) continue;
            var view = FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (view == IntPtr.Zero) continue;
            var list = FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
            if (list == IntPtr.Zero) continue;
            GetWindowThreadProcessId(list, out uint listOwner);
            if (listOwner != shellOwner) continue;
            owner = listOwner;
            return list;
        }
        return IntPtr.Zero;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? className, string? title);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int processId);
    [DllImport("kernel32.dll")] private static extern uint WaitForMultipleObjects(uint count, IntPtr[] handles, [MarshalAs(UnmanagedType.Bool)] bool waitAll, uint milliseconds);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr handle);
}
