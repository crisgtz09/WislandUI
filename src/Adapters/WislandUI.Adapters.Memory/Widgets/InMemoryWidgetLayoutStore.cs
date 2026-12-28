using System.Collections.Concurrent;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Widgets;

namespace WislandUI.Adapters.Memory.Widgets;

public sealed class InMemoryWidgetLayoutStore : IWidgetLayoutStore
{
    private readonly ConcurrentDictionary<Guid, WidgetInstance> widgets = new();

    public ValueTask<IReadOnlyList<WidgetInstance>> ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<WidgetInstance> snapshot = widgets.Values.OrderBy(widget => widget.Id).ToArray();
        return ValueTask.FromResult(snapshot);
    }

    public ValueTask<WidgetInstance?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        widgets.TryGetValue(id, out var widget);
        return ValueTask.FromResult<WidgetInstance?>(widget);
    }

    public ValueTask<bool> TryAddAsync(WidgetInstance instance, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(instance);
        return ValueTask.FromResult(widgets.TryAdd(instance.Id, instance));
    }

    public ValueTask<bool> TryReplaceAsync(
        WidgetInstance expected, WidgetInstance replacement, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(replacement);

        if (expected.Id != replacement.Id)
        {
            throw new ArgumentException("Replacement must preserve the widget identifier.", nameof(replacement));
        }

        return ValueTask.FromResult(widgets.TryUpdate(expected.Id, replacement, expected));
    }

    public ValueTask<bool> RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(widgets.TryRemove(id, out _));
    }
}
