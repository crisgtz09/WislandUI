using System.Runtime.InteropServices;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

internal static class MonitorBrightness
{
    public static int? Read(DisplayInfo display) => Access(display, null);
    public static int? Write(DisplayInfo display, int value) => Access(display, Math.Clamp(value, 0, 100));

    private static int? Access(DisplayInfo display, int? requested)
    {
        var rect = display.Bounds;
        var point = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        var monitor = MonitorFromPoint(point, 0);
        if (monitor == 0 || !GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count != 1) return null;
        var handles = new PhysicalMonitor[1];
        if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, handles)) return null;
        try
        {
            var target = handles[0].Handle;
            if (!GetMonitorBrightness(target, out uint min, out uint current, out uint max) || max <= min) return null;
            if (requested is int percent)
            {
                uint raw = min + (uint)Math.Round((max - min) * (percent / 100d));
                if (!SetMonitorBrightness(target, raw) || !GetMonitorBrightness(target, out min, out current, out max) || max <= min)
                    return null;
            }
            return (int)Math.Clamp(Math.Round(((double)current - min) * 100 / (max - min)), 0, 100);
        }
        finally { DestroyPhysicalMonitors(count, handles); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public nint Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("dxva2.dll")] private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out uint count);
    [DllImport("dxva2.dll")] private static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor, uint count, [Out] PhysicalMonitor[] handles);
    [DllImport("dxva2.dll")] private static extern bool DestroyPhysicalMonitors(uint count, [In] PhysicalMonitor[] handles);
    [DllImport("dxva2.dll")] private static extern bool GetMonitorBrightness(nint monitor, out uint min, out uint current, out uint max);
    [DllImport("dxva2.dll")] private static extern bool SetMonitorBrightness(nint monitor, uint value);
}
