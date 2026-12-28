using Microsoft.Data.Sqlite;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Widgets;

namespace WislandUI.Adapters.Sqlite.Widgets;

public sealed class SqliteWidgetLayoutStore : IWidgetLayoutStore
{
    private const int SchemaVersion = 1;
    private const string Columns = "id, definition_key, monitor_id, x, y, width, height";
    private readonly string connectionString;

    public SqliteWidgetLayoutStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        string fullPath = Path.GetFullPath(databasePath);

        if (string.IsNullOrWhiteSpace(Path.GetFileName(fullPath)))
        {
            throw new ArgumentException("A database filename is required.", nameof(databasePath));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
            DefaultTimeout = 5
        }.ToString();

        InitializeSchema();
    }

    public ValueTask<IReadOnlyList<WidgetInstance>> ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM widget_layout ORDER BY id";

        using var reader = command.ExecuteReader();
        var result = new List<WidgetInstance>();

        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            result.Add(ReadWidget(reader));
        }

        return ValueTask.FromResult<IReadOnlyList<WidgetInstance>>(result.AsReadOnly());
    }

    public ValueTask<WidgetInstance?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM widget_layout WHERE id = $id";
        command.Parameters.AddWithValue("$id", id.ToString("D"));

        using var reader = command.ExecuteReader();
        return ValueTask.FromResult<WidgetInstance?>(reader.Read() ? ReadWidget(reader) : null);
    }

    public ValueTask<bool> TryAddAsync(WidgetInstance instance, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(instance);

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO widget_layout (id, definition_key, monitor_id, x, y, width, height)
            VALUES ($id, $definition_key, $monitor_id, $x, $y, $width, $height)
            ON CONFLICT(id) DO NOTHING
            """;

        BindWidget(command, string.Empty, instance);
        return ValueTask.FromResult(command.ExecuteNonQuery() == 1);
    }

    public ValueTask<bool> TryReplaceAsync(
        WidgetInstance expected, WidgetInstance replacement, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(replacement);

        if (expected.Id != replacement.Id)
        {
            throw new ArgumentException("Replacement must preserve the widget identifier.", nameof(replacement));
        }

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE widget_layout
            SET id = $new_id, definition_key = $new_definition_key,
                monitor_id = $new_monitor_id, x = $new_x, y = $new_y,
                width = $new_width, height = $new_height
            WHERE id = $old_id
              AND definition_key = $old_definition_key
              AND monitor_id = $old_monitor_id
              AND x = $old_x AND y = $old_y
              AND width = $old_width AND height = $old_height
            """;

        BindWidget(command, "old_", expected);
        BindWidget(command, "new_", replacement);
        return ValueTask.FromResult(command.ExecuteNonQuery() == 1);
    }

    public ValueTask<bool> RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM widget_layout WHERE id = $id";
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        return ValueTask.FromResult(command.ExecuteNonQuery() == 1);
    }

    private void InitializeSchema()
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version";

        var version = Convert.ToInt32(command.ExecuteScalar());

        if (version > SchemaVersion || version < 0)
        {
            throw new InvalidOperationException($"Unsupported widget database schema version {version}.");
        }

        if (version == 0)
        {
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS widget_layout (
                    id TEXT NOT NULL PRIMARY KEY CHECK(length(id) = 36),
                    definition_key TEXT NOT NULL CHECK(length(trim(definition_key)) > 0),
                    monitor_id TEXT NOT NULL CHECK(length(trim(monitor_id)) > 0),
                    x INTEGER NOT NULL CHECK(x BETWEEN -2147483648 AND 2147483647),
                    y INTEGER NOT NULL CHECK(y BETWEEN -2147483648 AND 2147483647),
                    width INTEGER NOT NULL CHECK(width BETWEEN 1 AND 2147483647),
                    height INTEGER NOT NULL CHECK(height BETWEEN 1 AND 2147483647)
                ) STRICT;
                PRAGMA user_version = 1;
                """;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(connectionString);

        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static WidgetInstance ReadWidget(SqliteDataReader reader)
        => new(
            Guid.ParseExact(reader.GetString(0), "D"),
            reader.GetString(1),
            new WidgetPlacement(
                reader.GetString(2),
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetInt32(6)));

    private static void BindWidget(SqliteCommand command, string prefix, WidgetInstance instance)
    {
        command.Parameters.AddWithValue($"${prefix}id", instance.Id.ToString("D"));
        command.Parameters.AddWithValue($"${prefix}definition_key", instance.DefinitionKey);
        command.Parameters.AddWithValue($"${prefix}monitor_id", instance.Placement.MonitorId);
        command.Parameters.AddWithValue($"${prefix}x", instance.Placement.X);
        command.Parameters.AddWithValue($"${prefix}y", instance.Placement.Y);
        command.Parameters.AddWithValue($"${prefix}width", instance.Placement.Width);
        command.Parameters.AddWithValue($"${prefix}height", instance.Placement.Height);
    }
}
