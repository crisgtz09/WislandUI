using WislandUI.Domain.Widgets;

namespace WislandUI.Application.Ports.Inbound;

public interface IWidgetLayout
{
    ValueTask<IReadOnlyList<WidgetInstance>> ListAsync(CancellationToken cancellationToken = default);
    ValueTask<WidgetInstance> AddAsync(string definitionKey, WidgetPlacement placement, CancellationToken cancellationToken = default);
    ValueTask<WidgetInstance?> MoveAsync(Guid id, WidgetPlacement placement, CancellationToken cancellationToken = default);
    ValueTask<WidgetInstance?> EditAsync(WidgetInstance expected, string definitionKey, WidgetPlacement placement, CancellationToken cancellationToken = default);
    ValueTask<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default);
}
