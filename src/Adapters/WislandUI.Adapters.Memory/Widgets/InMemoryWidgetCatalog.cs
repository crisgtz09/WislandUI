using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Widgets;

namespace WislandUI.Adapters.Memory.Widgets;

public sealed class InMemoryWidgetCatalog : IWidgetCatalog
{
    private readonly Dictionary<string, WidgetDefinition> definitions;

    public InMemoryWidgetCatalog(IEnumerable<WidgetDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        this.definitions = definitions.ToDictionary(
            definition => definition.Key, StringComparer.OrdinalIgnoreCase);
    }

    public WidgetDefinition? Find(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return definitions.GetValueOrDefault(key);
    }

    public IReadOnlyList<WidgetDefinition> List()
        => definitions.Values.OrderBy(definition => definition.Key, StringComparer.Ordinal).ToArray();
}
