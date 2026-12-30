using WislandUI.Domain.ControlCenter;

namespace WislandUI.Application.Ports.Outbound;

public interface IControlLayouts
{
    ControlLayout Load(string monitorId);
    void Save(string monitorId, ControlLayout layout);
}
