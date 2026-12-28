using WislandUI.Domain.Widgets;

namespace WislandUI.Application.Ports.Outbound;

public interface IWidgetLayoutStore
{
    ValueTask<IReadOnlyList<WidgetInstance>> ListAsync(CancellationToken cancellationToken);
    ValueTask<WidgetInstance?> FindAsync(Guid id, CancellationToken cancellationToken);
    ValueTask<bool> TryAddAsync(WidgetInstance instance, CancellationToken cancellationToken);
    ValueTask<bool> TryReplaceAsync(WidgetInstance expected, WidgetInstance replacement, CancellationToken cancellationToken);
    ValueTask<bool> RemoveAsync(Guid id, CancellationToken cancellationToken);
}
