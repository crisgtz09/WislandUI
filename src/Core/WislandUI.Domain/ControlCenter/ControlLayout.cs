namespace WislandUI.Domain.ControlCenter;

public enum ControlTile { Wifi, Bluetooth, Brightness, Battery, Volume, Settings, FileExplorer, Media, TaskManager }

public sealed class ControlLayout
{
    public static IReadOnlyList<ControlTile> Catalog { get; } = Array.AsReadOnly(new[] { ControlTile.Wifi, ControlTile.Bluetooth, ControlTile.Battery, ControlTile.Settings,
        ControlTile.Brightness, ControlTile.Volume, ControlTile.FileExplorer, ControlTile.TaskManager, ControlTile.Media });
    public IReadOnlyList<ControlTile> Tiles { get; }

    public ControlLayout(IEnumerable<ControlTile> tiles)
    {
        var ordered = tiles.ToArray();
        if (ordered.Any(tile => !Enum.IsDefined(tile)) || ordered.Distinct().Count() != ordered.Length)
            throw new ArgumentException("The layout contains invalid or duplicate controls.", nameof(tiles));
        Tiles = Array.AsReadOnly(ordered);
    }

    public ControlLayout SetVisible(ControlTile tile, bool visible) =>
        new(visible ? Tiles.Append(tile).Distinct() : Tiles.Where(existing => existing != tile));

    public ControlLayout Move(ControlTile tile, int offset)
    {
        var ordered = Tiles.ToList();
        int index = ordered.IndexOf(tile);
        if (index >= 0)
        {
            ordered.RemoveAt(index);
            ordered.Insert((int)Math.Clamp((long)index + offset, 0, ordered.Count), tile);
        }
        return new(ordered);
    }
}
