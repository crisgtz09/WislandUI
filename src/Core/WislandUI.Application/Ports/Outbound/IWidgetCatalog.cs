using WislandUI.Domain.Widgets;

namespace WislandUI.Application.Ports.Outbound;

public interface IWidgetCatalog
{
    WidgetDefinition? Find(string key);
    IReadOnlyList<WidgetDefinition> List();
}
