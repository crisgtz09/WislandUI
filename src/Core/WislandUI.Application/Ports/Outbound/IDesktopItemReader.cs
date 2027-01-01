using WislandUI.Domain.Desktop;

namespace WislandUI.Application.Ports.Outbound;

public interface IDesktopItemReader
{
    IReadOnlyList<DesktopItem> Read();
}
