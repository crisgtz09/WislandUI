using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Core.Tests.Widgets;

public sealed class DesktopSurfaceLayoutTests
{
    [Fact]
    public void ReservesBarAndDockEvenForLegacyPlacements()
    {
        var display = new DisplayInfo("main", new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), true);
        var clock = DesktopSurfaceLayout.ResolveWidget(new WidgetPlacement("main", 0, 0, 328, 120), [display]);
        Assert.Equal(64, clock.Y);
        var gallery = DesktopSurfaceLayout.Gallery(display, false);
        Assert.Equal(950, gallery.Y + gallery.Height);
        Assert.Equal(226, gallery.Height);
    }

    [Fact]
    public void KeepsGalleryAndWidgetInsideSecondaryPortraitDisplay()
    {
        var display = new DisplayInfo("left", new(-1080, -200, 1080, 1920), new(-1080, -200, 1080, 1860), false, "DISPLAY2", 144);
        var content = DesktopSurfaceLayout.ContentArea(display);
        var widget = DesktopSurfaceLayout.ResolveWidget(new("left", 0, 2000, 328, 120), [display]);
        var gallery = DesktopSurfaceLayout.Gallery(display, false);
        Assert.Equal(content.Y + content.Height, widget.Y + widget.Height);
        Assert.Equal(content.Y + content.Height, gallery.Y + gallery.Height);
        Assert.Equal(-1080, gallery.X);
    }
}
