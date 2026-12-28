using WislandUI.Domain.Widgets;

namespace WislandUI.Core.Tests.Widgets;

public sealed class WidgetDomainTests
{
    [Theory]
    [InlineData(0, 100)]
    [InlineData(100, 0)]
    [InlineData(-1, 100)]
    public void PlacementRejectsInvalidDimensions(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new WidgetPlacement("display-1", 0, 0, width, height));
    }

    [Fact]
    public void PlacementSupportsNegativeCoordinates()
    {
        var placement = new WidgetPlacement("display-2", -1920, -100, 200, 100);

        Assert.Equal(-1920, placement.X);
        Assert.Equal(-100, placement.Y);
    }

    [Fact]
    public void DefinitionEnforcesMinimumWidgetSize()
    {
        var definition = new WidgetDefinition("clock", 100, 80);
        var placement = new WidgetPlacement("display-1", 0, 0, 99, 80);

        Assert.Throws<ArgumentOutOfRangeException>(() => definition.ValidatePlacement(placement));
    }

    [Fact]
    public void RelocationPreservesIdentityAndOriginalPlacement()
    {
        var original = new WidgetPlacement("display-1", 10, 10, 200, 100);
        var moved = new WidgetPlacement("display-2", 20, 20, 300, 150);
        var widget = new WidgetInstance(Guid.NewGuid(), "clock", original);

        var relocated = widget.Relocate(moved);

        Assert.Equal(widget.Id, relocated.Id);
        Assert.Equal(widget.DefinitionKey, relocated.DefinitionKey);
        Assert.Equal(original, widget.Placement);
        Assert.Equal(moved, relocated.Placement);
    }
}
