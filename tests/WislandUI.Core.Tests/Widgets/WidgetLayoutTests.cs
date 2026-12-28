using WislandUI.Adapters.Memory.Widgets;
using WislandUI.Application.UseCases;
using WislandUI.Domain.Widgets;

namespace WislandUI.Core.Tests.Widgets;

public sealed class WidgetLayoutTests
{
    private readonly WidgetLayoutService layout = new(
        new InMemoryWidgetCatalog([new WidgetDefinition("clock", 100, 80)]),
        new InMemoryWidgetLayoutStore());

    private static WidgetPlacement DefaultPlacement => new("display-1", 10, 20, 200, 100);

    [Fact]
    public async Task AddStoresRegisteredWidget()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var widget = await layout.AddAsync("CLOCK", DefaultPlacement, cancellationToken);
        var widgets = await layout.ListAsync(cancellationToken);

        Assert.NotEqual(Guid.Empty, widget.Id);
        Assert.Equal("clock", widget.DefinitionKey);
        Assert.Equal(widget, Assert.Single(widgets));
    }

    [Fact]
    public async Task AddRejectsUnregisteredType()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => layout.AddAsync("unknown", DefaultPlacement, cancellationToken).AsTask());
        Assert.Empty(await layout.ListAsync(cancellationToken));
    }

    [Fact]
    public async Task MoveUpdatesMonitorPositionAndSize()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var widget = await layout.AddAsync("clock", DefaultPlacement, cancellationToken);
        var placement = new WidgetPlacement("display-2", 50, 100, 300, 180);

        var updated = await layout.MoveAsync(widget.Id, placement, cancellationToken);

        Assert.NotNull(updated);
        Assert.Equal(widget.Id, updated.Id);
        Assert.Equal(placement, updated.Placement);
        Assert.Equal(updated, Assert.Single(await layout.ListAsync(cancellationToken)));
    }

    [Fact]
    public async Task MoveRejectsInvalidSizeWithoutChangingLayout()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var original = await layout.AddAsync("clock", DefaultPlacement, cancellationToken);
        var invalid = new WidgetPlacement("display-1", 0, 0, 10, 10);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => layout.MoveAsync(original.Id, invalid, cancellationToken).AsTask());

        Assert.Equal(original, Assert.Single(await layout.ListAsync(cancellationToken)));
    }

    [Fact]
    public async Task RemovingWidgetDoesNotRemoveOtherInstances()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await layout.AddAsync("clock", DefaultPlacement, cancellationToken);
        var second = await layout.AddAsync("clock", DefaultPlacement, cancellationToken);

        Assert.NotEqual(first.Id, second.Id);
        Assert.True(await layout.RemoveAsync(first.Id, cancellationToken));
        Assert.False(await layout.RemoveAsync(first.Id, cancellationToken));
        Assert.Null(await layout.MoveAsync(first.Id, DefaultPlacement, cancellationToken));
        Assert.Equal(second, Assert.Single(await layout.ListAsync(cancellationToken)));
    }

    [Fact]
    public async Task CancelledOperationDoesNotModifyLayout()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => layout.AddAsync("clock", DefaultPlacement, source.Token).AsTask());

        Assert.Empty(await layout.ListAsync(TestContext.Current.CancellationToken));
    }
}
