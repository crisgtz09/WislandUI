using WislandUI.Application.Ports.Inbound;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Application.UseCases;

public sealed class DesktopInfoService : IDesktopInfo
{
    private readonly IClock clock;
    private readonly IBatteryStatusReader battery;
    private readonly IDisplayTopology displays;

    public DesktopInfoService(IClock clock, IBatteryStatusReader battery, IDisplayTopology displays)
    {
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.battery = battery ?? throw new ArgumentNullException(nameof(battery));
        this.displays = displays ?? throw new ArgumentNullException(nameof(displays));
    }

    public DateTimeOffset GetLocalTime() => clock.GetLocalTime();
    public BatteryStatus GetBatteryStatus() => battery.GetStatus();
    public IReadOnlyList<DisplayInfo> GetDisplays() => displays.GetDisplays();
}
