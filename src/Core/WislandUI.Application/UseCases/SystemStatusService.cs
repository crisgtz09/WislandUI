using WislandUI.Application.Ports.Inbound;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Application.UseCases;

public sealed class SystemStatusService(IDesktopInfo desktop, IMemoryStatusReader memory) : ISystemStatus
{
    public SystemStatus Read() => new(desktop.GetBatteryStatus(), memory.GetStatus());
}
