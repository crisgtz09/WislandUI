using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Core.Tests.Widgets;

public sealed class WidgetViewportTests
{
    private static readonly DisplayInfo Primary = new("panel", new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), true);
    private static readonly DisplayInfo Left = new("external", new(-1440, -200, 1440, 2560),
        new(-1440, -160, 1440, 2520), false, "DISPLAY2", 144);

    [Fact]
    public void TemporaryFallbackPreservesPreferredMonitorAndLogicalOffsets()
    {
        var placement = new WidgetPlacement("external", 20, 40, 328, 120);
        Assert.Equal(new PixelBounds(20, 40, 328, 120), WidgetViewport.Resolve(placement, [Primary]));
        Assert.Equal(new PixelBounds(-1410, -100, 492, 180), WidgetViewport.Resolve(placement, [Primary, Left]));
    }

    [Fact]
    public void LegacyNameResolvesAndClipsInsidePortraitWorkArea()
    {
        var placement = new WidgetPlacement("display2", -10, int.MaxValue, 2000, 120);
        Assert.Equal(new PixelBounds(-1440, 2180, 1440, 180), WidgetViewport.Resolve(placement, [Primary, Left]));
    }

    [Fact]
    public void TransferKeepsRelativePositionAcrossDifferentScales()
    {
        var placement = new WidgetPlacement("panel", 796, 920, 328, 120);
        var moved = WidgetViewport.Transfer(placement, Primary, Left);
        Assert.Equal(new WidgetPlacement("external", 316, 1560, 328, 120), moved);
        Assert.Equal(placement, WidgetViewport.Transfer(moved, Left, Primary));
    }

    [Fact]
    public void MissingTopologyCanBeRetried()
    {
        var placement = new WidgetPlacement("panel", 0, 0, 328, 120);
        Assert.Throws<InvalidOperationException>(() => WidgetViewport.Resolve(placement, []));
    }
}
