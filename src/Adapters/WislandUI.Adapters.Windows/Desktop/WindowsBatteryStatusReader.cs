using System.ComponentModel;
using System.Runtime.InteropServices;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Windows.Desktop;

public sealed class WindowsBatteryStatusReader : IBatteryStatusReader
{
    public BatteryStatus GetStatus()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows power status requires Windows.");
        }

        if (!GetSystemPowerStatus(out var status))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return MapStatus(status.AcLineStatus, status.BatteryFlag, status.BatteryLifePercent);
    }

    internal static BatteryStatus MapStatus(byte acLineStatus, byte batteryFlag, byte batteryLifePercent)
    {
        bool? connected = acLineStatus switch { 0 => false, 1 => true, _ => null };

        if (batteryFlag == 255)
        {
            int? knownPercentage = batteryLifePercent <= 100 ? batteryLifePercent : null;
            return new BatteryStatus(knownPercentage.HasValue ? true : null, connected, null, knownPercentage);
        }

        if ((batteryFlag & 128) != 0)
        {
            return new BatteryStatus(false, connected, false, null);
        }

        return new BatteryStatus(true, connected, (batteryFlag & 8) != 0,
            batteryLifePercent <= 100 ? batteryLifePercent : null);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }
}
