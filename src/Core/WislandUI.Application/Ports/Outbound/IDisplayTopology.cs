using WislandUI.Domain.Desktop;

namespace WislandUI.Application.Ports.Outbound;

public interface IDisplayTopology
{
    IReadOnlyList<DisplayInfo> GetDisplays();
}
