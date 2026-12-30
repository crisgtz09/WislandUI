using Microsoft.Data.Sqlite;
using WislandUI.Adapters.Memory.Widgets;
using WislandUI.Adapters.Sqlite.Widgets;
using WislandUI.Application.UseCases;
using WislandUI.Domain.Widgets;

namespace WislandUI.Persistence.Tests;

public sealed class SqliteWidgetLayoutStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "wislandui-tests", Guid.NewGuid().ToString("N"));
    private string DatabasePath => Path.Combine(directory, "layout.sqlite3");

    private static WidgetInstance NewWidget() => new(
        Guid.NewGuid(), "clock", new WidgetPlacement("display-1", -100, 20, 200, 100));

    [Fact]
    public async Task LayoutSurvivesStoreRecreation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var catalog = new InMemoryWidgetCatalog([new WidgetDefinition("clock", 100, 80)]);
        var firstLayout = new WidgetLayoutService(catalog, new SqliteWidgetLayoutStore(DatabasePath));

        var widget = await firstLayout.AddAsync("clock", NewWidget().Placement, cancellationToken);
        var moved = await firstLayout.MoveAsync(widget.Id, new WidgetPlacement("display-2", 30, 40, 220, 150), cancellationToken);

        var reopenedLayout = new WidgetLayoutService(catalog, new SqliteWidgetLayoutStore(DatabasePath));
        Assert.NotNull(moved);
        Assert.Equal(moved, Assert.Single(await reopenedLayout.ListAsync(cancellationToken)));
    }

    [Fact]
    public async Task EditPersistsFaceAndSizeTogetherAndRejectsAStaleGallery()
    {
        var token = TestContext.Current.CancellationToken;
        var catalog = new InMemoryWidgetCatalog([new("clock", 100, 80), new("clock.analog", 100, 100)]);
        WidgetLayoutService Open() => new(catalog, new SqliteWidgetLayoutStore(DatabasePath));
        var original = await Open().AddAsync("clock", NewWidget().Placement, token);
        var placement = new WidgetPlacement("external", 10, 90, 170, 170);
        var edited = await Open().EditAsync(original, "clock.analog", placement, token);
        Assert.NotNull(edited);
        Assert.Equal(original.Id, edited.Id);
        Assert.Equal("clock.analog", edited.DefinitionKey);
        Assert.Equal(placement, edited.Placement);
        Assert.Null(await Open().EditAsync(original, "clock", original.Placement, token));
        Assert.Equal(edited, Assert.Single(await Open().ListAsync(token)));
    }

    [Fact]
    public async Task DuplicateIdentifierDoesNotOverwriteStoredWidget()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var store = new SqliteWidgetLayoutStore(DatabasePath);
        var widget = NewWidget();
        var changed = widget.Relocate(new WidgetPlacement("display-2", 0, 0, 120, 120));

        Assert.True(await store.TryAddAsync(widget, cancellationToken));
        Assert.False(await store.TryAddAsync(changed, cancellationToken));
        Assert.Equal(widget, await store.FindAsync(widget.Id, cancellationToken));
    }

    [Fact]
    public async Task StaleReplacementDoesNotOverwriteNewerPlacement()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = new SqliteWidgetLayoutStore(DatabasePath);
        var second = new SqliteWidgetLayoutStore(DatabasePath);
        var original = NewWidget();

        Assert.True(await first.TryAddAsync(original, cancellationToken));
        var updated = original.Relocate(new WidgetPlacement("display-2", 0, 0, 220, 140));
        var stale = original.Relocate(new WidgetPlacement("display-3", 0, 0, 220, 140));

        Assert.True(await first.TryReplaceAsync(original, updated, cancellationToken));
        Assert.False(await second.TryReplaceAsync(original, stale, cancellationToken));
        Assert.Equal(updated, await second.FindAsync(original.Id, cancellationToken));
    }

    [Fact]
    public async Task RemovalPersistsAcrossStoreRecreation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var store = new SqliteWidgetLayoutStore(DatabasePath);
        var widget = NewWidget();
        var other = NewWidget();

        Assert.True(await store.TryAddAsync(widget, cancellationToken));
        Assert.True(await store.TryAddAsync(other, cancellationToken));
        Assert.True(await store.RemoveAsync(widget.Id, cancellationToken));
        Assert.False(await store.RemoveAsync(widget.Id, cancellationToken));

        var reopened = new SqliteWidgetLayoutStore(DatabasePath);
        Assert.Null(await reopened.FindAsync(widget.Id, cancellationToken));
        Assert.Equal(other, Assert.Single(await reopened.ListAsync(cancellationToken)));
    }

    [Fact]
    public async Task TextFieldsRoundTripWithoutChangingSql()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var store = new SqliteWidgetLayoutStore(DatabasePath);
        var widget = new WidgetInstance(
            Guid.NewGuid(), "clock' ; --", new WidgetPlacement("monitor's name", 0, 0, 200, 100));

        Assert.True(await store.TryAddAsync(widget, cancellationToken));
        Assert.Equal(widget, await store.FindAsync(widget.Id, cancellationToken));
    }

    [Fact]
    public async Task CancelledWriteDoesNotPersist()
    {
        var store = new SqliteWidgetLayoutStore(DatabasePath);
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => store.TryAddAsync(NewWidget(), source.Token).AsTask());

        Assert.Empty(await store.ListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void NewerDatabaseSchemaIsRejected()
    {
        Directory.CreateDirectory(directory);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Pooling = false
        }.ToString();

        using (var connection = new SqliteConnection(connectionString))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version = 99";
            command.ExecuteNonQuery();
        }

        Assert.Throws<InvalidOperationException>(() => new SqliteWidgetLayoutStore(DatabasePath));
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
