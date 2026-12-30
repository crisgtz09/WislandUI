using WislandUI.Domain.Desktop;

namespace WislandUI.Domain.Widgets;

public static class WidgetStack
{
    public static WidgetPlacement Next(DisplayInfo display, IReadOnlyList<WidgetPlacement> occupied, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        const int margin = 24;
        const int top = 68;
        const int gap = 12;
        int maxX = Math.Max(0, (int)Math.Floor(display.WorkArea.Width / display.Scale) - width);
        int maxY = Math.Max(0, (int)Math.Floor(display.WorkArea.Height / display.Scale) - height);
        var candidates = occupied.Where(item => StringComparer.OrdinalIgnoreCase.Equals(item.MonitorId, display.Id) ||
            StringComparer.OrdinalIgnoreCase.Equals(item.MonitorId, display.DeviceName)).ToArray();
        var xs = new[] { Math.Min(margin, maxX), maxX }.Concat(candidates.Select(item =>
            (int)Math.Clamp((long)item.X + item.Width + gap, 0, maxX))).Distinct().Order();
        var ys = new[] { Math.Min(top, maxY), maxY }.Concat(candidates.Select(item =>
            (int)Math.Clamp((long)item.Y + item.Height + gap, 0, maxY))).Distinct().Order();
        foreach (int x in xs)
        foreach (int y in ys)
        {
            var placement = new WidgetPlacement(display.Id, x, y, width, height);
            if (!candidates.Any(item => Intersects(placement, item))) return placement;
        }
        return new WidgetPlacement(display.Id, Math.Min(margin, maxX), Math.Min(top, maxY), width, height);
    }

    private static bool Intersects(WidgetPlacement a, WidgetPlacement b) =>
        a.X < (long)b.X + b.Width && (long)a.X + a.Width > b.X &&
        a.Y < (long)b.Y + b.Height && (long)a.Y + a.Height > b.Y;
}
