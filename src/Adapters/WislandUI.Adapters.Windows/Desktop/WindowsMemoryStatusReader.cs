using System.Runtime.InteropServices;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Windows.Desktop;

public sealed class WindowsMemoryStatusReader : IMemoryStatusReader
{
    public MemoryStatus? GetStatus()
    {
        var status = new NativeMemoryStatus { Length = (uint)Marshal.SizeOf<NativeMemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status) || status.TotalPhysical == 0 || status.AvailablePhysical > status.TotalPhysical)
            return null;
        return new MemoryStatus(status.TotalPhysical, status.AvailablePhysical);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref NativeMemoryStatus status);
}
