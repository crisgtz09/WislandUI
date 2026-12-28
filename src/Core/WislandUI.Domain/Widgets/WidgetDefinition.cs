namespace WislandUI.Domain.Widgets;

public sealed record WidgetDefinition
{
    public WidgetDefinition(string key, int minimumWidth, int minimumHeight)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumHeight);

        Key = key;
        MinimumWidth = minimumWidth;
        MinimumHeight = minimumHeight;
    }

    public string Key { get; }
    public int MinimumWidth { get; }
    public int MinimumHeight { get; }

    public void ValidatePlacement(WidgetPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);

        if (placement.Width < MinimumWidth || placement.Height < MinimumHeight)
        {
            throw new ArgumentOutOfRangeException(
                nameof(placement), $"Widget '{Key}' requires a minimum size of {MinimumWidth}x{MinimumHeight}.");
        }
    }
}
