namespace WislandUI.Domain.Desktop;

public sealed record DisplayInfo
{
    public DisplayInfo(string id, PixelBounds bounds, PixelBounds workArea, bool isPrimary, string? deviceName = null, uint dpi = 96)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(workArea);

        ArgumentOutOfRangeException.ThrowIfZero(dpi);
        DeviceName = deviceName ?? id;
        Dpi = dpi;
        Id = id;
        Bounds = bounds;
        WorkArea = workArea;
        IsPrimary = isPrimary;
    }

    public string DeviceName { get; }
    public uint Dpi { get; }
    public double Scale => Dpi / 96d;
    public string Id { get; }
    public PixelBounds Bounds { get; }
    public PixelBounds WorkArea { get; }
    public bool IsPrimary { get; }
}
