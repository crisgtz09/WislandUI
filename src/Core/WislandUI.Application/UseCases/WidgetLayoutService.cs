using WislandUI.Application.Ports.Inbound;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Widgets;

namespace WislandUI.Application.UseCases;

public sealed class WidgetLayoutService : IWidgetLayout
{
    private readonly IWidgetCatalog catalog;
    private readonly IWidgetLayoutStore store;

    public WidgetLayoutService(IWidgetCatalog catalog, IWidgetLayoutStore store)
    {
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public ValueTask<IReadOnlyList<WidgetInstance>> ListAsync(CancellationToken cancellationToken = default)
        => store.ListAsync(cancellationToken);

    public async ValueTask<WidgetInstance> AddAsync(
        string definitionKey, WidgetPlacement placement, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var definition = GetDefinition(definitionKey);
        definition.ValidatePlacement(placement);

        var widget = new WidgetInstance(Guid.NewGuid(), definition.Key, placement);
        if (!await store.TryAddAsync(widget, cancellationToken))
        {
            throw new InvalidOperationException("The widget identifier already exists.");
        }

        return widget;
    }

    public async ValueTask<WidgetInstance?> MoveAsync(
        Guid id, WidgetPlacement placement, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(placement);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = await store.FindAsync(id, cancellationToken);
            if (current is null)
            {
                return null;
            }

            GetDefinition(current.DefinitionKey).ValidatePlacement(placement);
            var updated = current.Relocate(placement);

            if (await store.TryReplaceAsync(current, updated, cancellationToken))
            {
                return updated;
            }
        }
    }

    public async ValueTask<WidgetInstance?> EditAsync(WidgetInstance expected, string definitionKey,
        WidgetPlacement placement, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var definition = GetDefinition(definitionKey);
        definition.ValidatePlacement(placement);
        var updated = new WidgetInstance(expected.Id, definition.Key, placement);
        return await store.TryReplaceAsync(expected, updated, cancellationToken) ? updated : null;
    }

    public ValueTask<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
        => store.RemoveAsync(id, cancellationToken);

    private WidgetDefinition GetDefinition(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return catalog.Find(key) ?? throw new KeyNotFoundException($"Unknown widget type '{key}'.");
    }
}
