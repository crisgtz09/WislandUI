using WislandUI.Domain.Desktop;

namespace WislandUI.Domain.Widgets;

public static class WidgetStack
{
    public static WidgetPlacement Next(DisplayInfo display, IReadOnlyList<WidgetPlacement> occupied, int width, int height)
        => TryNext(display, occupied, width, height) ?? throw new InvalidOperationException("No free widget placement is available.");

    public static WidgetPlacement? TryNext(DisplayInfo display, IReadOnlyList<WidgetPlacement> occupied, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        const int margin = 24;
        const int top = 68;
        const int gap = 12;
        int logicalWidth = (int)Math.Floor(display.WorkArea.Width / display.Scale);
        int logicalHeight = (int)Math.Floor(display.WorkArea.Height / display.Scale);
        int maxX = logicalWidth - width;
        int maxY = logicalHeight - DesktopSurfaceLayout.BottomInset - height;
        if (maxX < 0 || maxY < DesktopSurfaceLayout.TopInset) return null;
        int leftLimit = logicalWidth >= 900 ? Math.Max(0, logicalWidth - 368 - width) : maxX;
        var candidates = occupied.Where(item => StringComparer.OrdinalIgnoreCase.Equals(item.MonitorId, display.Id) ||
            StringComparer.OrdinalIgnoreCase.Equals(item.MonitorId, display.DeviceName)).ToArray();
        var xs = new[] { Math.Min(margin, maxX), maxX }.Concat(candidates.Select(item =>
            (int)Math.Clamp((long)item.X + item.Width + gap, 0, maxX))).Distinct().Order();
        var ys = new[] { Math.Min(top, maxY), maxY }.Concat(candidates.Select(item =>
            (int)Math.Clamp((long)item.Y + item.Height + gap, 0, maxY))).Distinct().Order();
        foreach (int x in xs.OrderBy(x => x > leftLimit).ThenBy(x => x))
        foreach (int y in ys.Where(y => y >= DesktopSurfaceLayout.TopInset))
        {
            var placement = new WidgetPlacement(display.Id, x, y, width, height);
            if (!candidates.Any(item => Intersects(placement, item))) return placement;
        }
        return null;
    }

    private static bool Intersects(WidgetPlacement a, WidgetPlacement b) =>
        a.X < (long)b.X + b.Width && (long)a.X + a.Width > b.X &&
        a.Y < (long)b.Y + b.Height && (long)a.Y + a.Height > b.Y;
}

