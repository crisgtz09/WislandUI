using WislandUI.Domain.Desktop;

namespace WislandUI.Application.Ports.Outbound;

public interface IBatteryStatusReader
{
    BatteryStatus GetStatus();
}
