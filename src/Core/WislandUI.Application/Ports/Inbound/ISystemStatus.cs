using WislandUI.Domain.Desktop;

namespace WislandUI.Application.Ports.Inbound;

public interface ISystemStatus
{
    SystemStatus Read();
}
