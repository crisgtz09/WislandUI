using WislandUI.Domain.Desktop;

namespace WislandUI.Application.Ports.Outbound;

public interface IMemoryStatusReader
{
    MemoryStatus? GetStatus();
}
