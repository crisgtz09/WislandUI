using WislandUI.Adapters.Sqlite.ControlCenter;
using WislandUI.Domain.ControlCenter;

namespace WislandUI.Persistence.Tests;

public sealed class ControlLayoutTests
{
    [Fact]
    public void EmptyAndReorderedPanelsSurviveRestartIndependently()
    {
        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.sqlite3");
        try
        {
            var store = new SqliteControlLayouts(file);
            var layout = store.Load("left");
            foreach (var tile in ControlLayout.Catalog) layout = layout.SetVisible(tile, false);
            store.Save("left", layout);
            store = new(file);
            Assert.Empty(store.Load("left").Tiles);
            Assert.Equal(ControlLayout.Catalog.ToArray(), store.Load("right").Tiles.ToArray());
            layout = layout.SetVisible(ControlTile.Brightness, true).SetVisible(ControlTile.Wifi, true)
                .SetVisible(ControlTile.Wifi, true).Move(ControlTile.Wifi, -1);
            store.Save("left", layout);
            Assert.Equal(new[] { ControlTile.Wifi, ControlTile.Brightness }, new SqliteControlLayouts(file).Load("left").Tiles);
        }
        finally { File.Delete(file); }
    }
}
