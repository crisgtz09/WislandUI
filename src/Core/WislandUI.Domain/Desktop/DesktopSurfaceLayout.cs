using WislandUI.Domain.Widgets;

namespace WislandUI.Domain.Desktop;

public static class DesktopSurfaceLayout
{
    public const int TopInset = 64;
    public const int BottomInset = 90;

    public static PixelBounds ContentArea(DisplayInfo display)
    {
        var work = display.WorkArea;
        int top = Math.Min((int)Math.Round(TopInset * display.Scale), Math.Max(0, work.Height - 1));
        int bottom = Math.Min((int)Math.Round(BottomInset * display.Scale), Math.Max(0, work.Height - top - 1));
        return new PixelBounds(work.X, work.Y + top, work.Width, work.Height - top - bottom);
    }

    public static PixelBounds ResolveWidget(WidgetPlacement placement, IReadOnlyList<DisplayInfo> displays)
    {
        var display = WidgetViewport.Find(placement.MonitorId, displays) ??
            displays.FirstOrDefault(d => d.IsPrimary) ?? displays.First();
        var content = ContentArea(display);
        var desired = WidgetViewport.Resolve(placement, displays);
        int width = Math.Min(content.Width, desired.Width);
        int height = Math.Min(content.Height, desired.Height);
        return new PixelBounds(Math.Clamp(desired.X, content.X, content.X + content.Width - width),
            Math.Clamp(desired.Y, content.Y, content.Y + content.Height - height), width, height);
    }

    public static PixelBounds Gallery(DisplayInfo display, bool folded)
    {
        var content = ContentArea(display);
        int width = Math.Min(content.Width, Math.Max(1, (int)Math.Round(920 * display.Scale)));
        int height = Math.Min(content.Height, Math.Max(1, (int)Math.Round((folded ? 76 : 350) * display.Scale)));
        return new PixelBounds(content.X + (content.Width - width) / 2, content.Y + content.Height - height, width, height);
    }
}
