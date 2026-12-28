namespace WislandUI.Domain.Widgets;

public sealed record WidgetPlacement
{
    public WidgetPlacement(string monitorId, int x, int y, int width, int height)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(monitorId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        MonitorId = monitorId;
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public string MonitorId { get; }
    public int X { get; }
    public int Y { get; }
    public int Width { get; }
    public int Height { get; }
}
