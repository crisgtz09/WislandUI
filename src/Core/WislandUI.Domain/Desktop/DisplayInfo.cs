namespace WislandUI.Domain.Desktop;

public sealed record DisplayInfo
{
    public DisplayInfo(string id, PixelBounds bounds, PixelBounds workArea, bool isPrimary)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(workArea);

        Id = id;
        Bounds = bounds;
        WorkArea = workArea;
        IsPrimary = isPrimary;
    }

    public string Id { get; }
    public PixelBounds Bounds { get; }
    public PixelBounds WorkArea { get; }
    public bool IsPrimary { get; }
}
