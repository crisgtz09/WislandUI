using WislandUI.Domain.Desktop;

namespace WislandUI.Application.Ports.Inbound;

public interface IDesktopOrganization
{
    IReadOnlyList<DesktopItem> List();
}
