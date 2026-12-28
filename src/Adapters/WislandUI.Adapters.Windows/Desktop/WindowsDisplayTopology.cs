using System.ComponentModel;
using System.Runtime.InteropServices;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Windows.Desktop;

public sealed class WindowsDisplayTopology : IDisplayTopology
{
    public IReadOnlyList<DisplayInfo> GetDisplays()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows display enumeration requires Windows.");
        }

        var displays = new List<DisplayInfo>();
        Exception? callbackError = null;

        bool succeeded = EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
        {
            try
            {
                var info = new MonitorInfo
                {
                    Size = (uint)Marshal.SizeOf<MonitorInfo>(),
                    DeviceName = string.Empty
                };

                if (!GetMonitorInfo(monitor, ref info))
                {
                    callbackError = new Win32Exception(Marshal.GetLastWin32Error());
                    return false;
                }

                if (info.Monitor.Right <= info.Monitor.Left || info.Monitor.Bottom <= info.Monitor.Top ||
                    info.Work.Right <= info.Work.Left || info.Work.Bottom <= info.Work.Top)
                {
                    return true;
                }

                displays.Add(new DisplayInfo(info.DeviceName, ToBounds(info.Monitor), ToBounds(info.Work),
                    (info.Flags & 1) != 0));

                return true;
            }
            catch (Exception exception)
            {
                callbackError = exception;
                return false;
            }
        }, IntPtr.Zero);

        if (callbackError is not null)
        {
            throw new InvalidOperationException("Unable to read display geometry.", callbackError);
        }

        if (!succeeded)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return displays.OrderByDescending(display => display.IsPrimary)
            .ThenBy(display => display.Id, StringComparer.Ordinal).ToArray();
    }

    private static PixelBounds ToBounds(NativeRect rect)
        => new(rect.Left, rect.Top, checked(rect.Right - rect.Left), checked(rect.Bottom - rect.Top));

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr deviceContext, IntPtr rect, IntPtr data);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(
        IntPtr deviceContext, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public uint Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }
}
