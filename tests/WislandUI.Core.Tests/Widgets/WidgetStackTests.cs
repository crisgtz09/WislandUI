using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Core.Tests.Widgets;

public sealed class WidgetStackTests
{
    [Fact]
    public void PlacesNextCardBelowClockWithGap()
    {
        var display = new DisplayInfo("main", new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), true);
        var clock = new WidgetPlacement("main", 24, 68, 328, 120);
        Assert.Equal(new WidgetPlacement("main", 24, 200, 328, 114), WidgetStack.Next(display, [clock], 328, 114));
    }

    [Fact]
    public void UsesLogicalCoordinatesOnSecondaryMonitor()
    {
        var display = new DisplayInfo("left", new(-1080, -200, 1080, 1920), new(-1080, -200, 1080, 1860), false, "DISPLAY2", 144);
        var unrelated = new WidgetPlacement("main", 24, 68, 328, 120);
        var placement = WidgetStack.Next(display, [unrelated], 328, 114);
        Assert.Equal(new WidgetPlacement("left", 24, 68, 328, 114), placement);
        Assert.Equal(new PixelBounds(-1044, -98, 492, 171), WidgetViewport.Resolve(placement, [display]));
    }

    [Fact]
    public void RejectsWidgetsWhenContentAreaIsFull()
    {
        var display = new DisplayInfo("small", new(0, 0, 400, 420), new(0, 0, 400, 400), true);
        var occupied = new WidgetPlacement("small", 0, 64, 400, 246);
        Assert.Null(WidgetStack.TryNext(display, [occupied], 150, 120));
        Assert.Null(WidgetStack.TryNext(display, [], 450, 120));
    }

    [Fact]
    public void ReportsUsedPhysicalMemory()
    {
        var memory = new MemoryStatus(16, 4);
        Assert.Equal(12UL, memory.UsedBytes);
        Assert.Equal(75, memory.Percentage);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MemoryStatus(16, 17));
    }
}

