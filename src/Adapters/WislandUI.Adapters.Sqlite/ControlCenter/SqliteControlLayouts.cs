using Microsoft.Data.Sqlite;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.ControlCenter;

namespace WislandUI.Adapters.Sqlite.ControlCenter;

public sealed class SqliteControlLayouts : IControlLayouts
{
    private readonly string connectionString;

    public SqliteControlLayouts(string path)
    {
        connectionString = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE IF NOT EXISTS control_panels(monitor TEXT PRIMARY KEY, tiles TEXT NOT NULL)";
        command.ExecuteNonQuery();
    }

    public ControlLayout Load(string monitorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(monitorId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT tiles FROM control_panels WHERE monitor = $id";
        command.Parameters.AddWithValue("$id", monitorId);
        if (command.ExecuteScalar() is not string saved) return new(ControlLayout.Catalog);
        if (saved is "Wifi,Bluetooth,Brightness,Battery" or "Wifi,Bluetooth,Brightness,Battery,Volume" or
            "Wifi,Bluetooth,Brightness,Battery,Volume,Settings,FileExplorer" or
            "Wifi,Bluetooth,Brightness,Battery,Volume,Settings,FileExplorer,Media")
            return new(ControlLayout.Catalog);
        return new(saved.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<ControlTile>));
    }

    public void Save(string monitorId, ControlLayout layout)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(monitorId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO control_panels(monitor,tiles) VALUES ($id,$tiles)
            ON CONFLICT(monitor) DO UPDATE SET tiles = excluded.tiles
            """;
        command.Parameters.AddWithValue("$id", monitorId);
        command.Parameters.AddWithValue("$tiles", string.Join(',', layout.Tiles));
        command.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        return connection;
    }
}
