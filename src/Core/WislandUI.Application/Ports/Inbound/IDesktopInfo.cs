using WislandUI.Domain.Desktop;

namespace WislandUI.Application.Ports.Inbound;

public interface IDesktopInfo
{
    DateTimeOffset GetLocalTime();
    BatteryStatus GetBatteryStatus();
    IReadOnlyList<DisplayInfo> GetDisplays();
}
