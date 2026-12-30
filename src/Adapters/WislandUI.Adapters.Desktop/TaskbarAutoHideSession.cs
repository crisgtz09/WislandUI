using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace WislandUI.Adapters.Desktop;

public sealed class TaskbarAutoHideSession : IDisposable
{
    public const string WatchdogArgument = "--taskbar-restore-watchdog";
    private const uint AutoHide = 1;
    private uint original;
    private bool ownsChange;
    private Process? watchdog;
    private EventWaitHandle? cancel;

    public bool OwnsChange => ownsChange;
    public bool Enabled => (ReadState() & AutoHide) != 0;

    public bool TryEnable()
    {
        if (Enabled) return true;
        if (FindWindow("Shell_TrayWnd", null) == IntPtr.Zero || Environment.ProcessPath is not string executable) return false;
        original = ReadState();
        string nonce = Guid.NewGuid().ToString("N");
        Process? child = null;
        EventWaitHandle? cancellation = null;
        bool applied = false;
        try
        {
            using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, Name(nonce, "Ready"));
            cancellation = new EventWaitHandle(false, EventResetMode.ManualReset, Name(nonce, "Cancel"));
            using var parent = Process.GetCurrentProcess();
            var start = new ProcessStartInfo(executable) { UseShellExecute = false };
            start.ArgumentList.Add(WatchdogArgument);
            start.ArgumentList.Add(parent.Id.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(parent.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(original.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(nonce);
            child = Process.Start(start);
            if (child is null || !ready.WaitOne(TimeSpan.FromSeconds(8)) || child.HasExited || ReadState() != original) return false;
            SetState(original | AutoHide);
            applied = true;
            if (!Enabled) return false;
            ownsChange = true;
            watchdog = child;
            cancel = cancellation;
            child = null;
            cancellation = null;
            return true;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;
        }
        finally
        {
            if (applied && !ownsChange) Restore(original);
            cancellation?.Set();
            cancellation?.Dispose();
            child?.Dispose();
        }
    }

    public bool TryDisable()
    {
        if (!ownsChange) return true;
        Restore(original);
        if (ReadState() == (original | AutoHide)) return false;
        cancel?.Set();
        cancel?.Dispose();
        watchdog?.Dispose();
        cancel = null;
        watchdog = null;
        ownsChange = false;
        return true;
    }

    public void Refresh()
    {
        if (ownsChange && (watchdog is null || watchdog.HasExited || !Enabled)) TryDisable();
    }

    public void Dispose()
    {
        if (!TryDisable())
        {
            watchdog?.Dispose();
            cancel?.Dispose();
        }
    }

    public static void RunWatchdog(string[] args)
    {
        if (args.Length != 6 || args[1] != WatchdogArgument ||
            !int.TryParse(args[2], out int pid) || !long.TryParse(args[3], out long started) ||
            !uint.TryParse(args[4], out uint previous) || previous > 3 ||
            !Guid.TryParseExact(args[5], "N", out _)) return;
        try
        {
            using var parent = Process.GetProcessById(pid);
            if (parent.StartTime.ToUniversalTime().Ticks != started) return;
            using var ready = EventWaitHandle.OpenExisting(Name(args[5], "Ready"));
            using var cancel = EventWaitHandle.OpenExisting(Name(args[5], "Cancel"));
            ready.Set();
            while (!cancel.WaitOne(250))
            {
                if (!parent.HasExited) continue;
                Restore(previous);
                return;
            }
        }
        catch (Exception error) when (error is ArgumentException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or WaitHandleCannotBeOpenedException or InvalidOperationException) { }
    }

    private static void Restore(uint previous)
    {
        if (ReadState() == (previous | AutoHide) && (previous & AutoHide) == 0) SetState(previous);
    }

    private static string Name(string nonce, string suffix) => $"Local\\WislandUI.TaskbarRestore.{nonce}.{suffix}";

    private static uint ReadState()
    {
        var data = new AppBarData { Size = (uint)Marshal.SizeOf<AppBarData>() };
        return (uint)SHAppBarMessage(4, ref data).ToUInt64();
    }

    private static void SetState(uint state)
    {
        var data = new AppBarData { Size = (uint)Marshal.SizeOf<AppBarData>(), Window = FindWindow("Shell_TrayWnd", null), Param = new IntPtr(state) };
        if (data.Window != IntPtr.Zero) SHAppBarMessage(10, ref data);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public uint Size;
        public IntPtr Window;
        public uint Callback;
        public uint Edge;
        public int Left, Top, Right, Bottom;
        public IntPtr Param;
    }

    [DllImport("shell32.dll")] private static extern UIntPtr SHAppBarMessage(uint message, ref AppBarData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string? title);
}
