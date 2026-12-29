using WislandUI.Domain.Desktop;

namespace WislandUI.Domain.Widgets;

public static class WidgetViewport
{
    public static DisplayInfo? Find(string id, IReadOnlyList<DisplayInfo> displays)
        => displays.FirstOrDefault(d => StringComparer.OrdinalIgnoreCase.Equals(d.Id, id))
            ?? displays.FirstOrDefault(d => StringComparer.OrdinalIgnoreCase.Equals(d.DeviceName, id));

    public static WidgetPlacement Transfer(WidgetPlacement placement, DisplayInfo source, DisplayInfo destination)
    {
        int Map(int offset, int size, int from, int to)
        {
            double available = Math.Max(0, from / source.Scale - size);
            double ratio = available == 0 ? 0 : Math.Clamp(offset / available, 0, 1);
            double target = Math.Max(0, to / destination.Scale - size);
            return (int)Math.Min(int.MaxValue, Math.Round(ratio * target));
        }

        return new WidgetPlacement(destination.Id,
            Map(placement.X, placement.Width, source.WorkArea.Width, destination.WorkArea.Width),
            Map(placement.Y, placement.Height, source.WorkArea.Height, destination.WorkArea.Height),
            placement.Width, placement.Height);
    }

    public static PixelBounds Resolve(WidgetPlacement placement, IReadOnlyList<DisplayInfo> displays)
    {
        var display = Find(placement.MonitorId, displays)
            ?? displays.FirstOrDefault(d => d.IsPrimary)
            ?? displays.FirstOrDefault()
            ?? throw new InvalidOperationException("No usable monitor was found.");
        var work = display.WorkArea;
        int Pixels(int value, int min, int max)
            => (int)Math.Clamp(Math.Round(value * display.Scale), min, max);

        int width = Pixels(placement.Width, 1, work.Width);
        int height = Pixels(placement.Height, 1, work.Height);
        return new PixelBounds(
            checked(work.X + Pixels(placement.X, 0, work.Width - width)),
            checked(work.Y + Pixels(placement.Y, 0, work.Height - height)), width, height);
    }
}
