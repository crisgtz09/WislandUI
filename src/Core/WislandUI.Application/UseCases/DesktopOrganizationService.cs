using WislandUI.Application.Ports.Inbound;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Application.UseCases;

public sealed class DesktopOrganizationService(IDesktopItemReader reader) : IDesktopOrganization
{
    public IReadOnlyList<DesktopItem> List() => reader.Read()
        .DistinctBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
        .OrderBy(item => item.Kind)
        .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
        .ToArray();
}
