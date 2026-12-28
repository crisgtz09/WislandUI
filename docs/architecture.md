# Widget foundation

The domain owns widget identity, dimensions, and placement. A placement stores monitor identity, position, and dimensions in device-independent pixels. Platform adapters must translate these coordinates to their native coordinate system.

The application exposes the layout through `IWidgetLayout`. Catalog and storage are outbound ports. Storage replacements use an expected instance as a concurrency check so that concurrent operations do not silently overwrite a newer layout.

The memory adapter provides a process-local implementation of both outbound ports. It does not persist data across restarts.

The SQLite adapter implements the same layout storage port for a local database file. All data values are bound as SQL parameters. The schema is initialized in a transaction and versioned using SQLite's user version. A single conditional update handles replacement without overwriting a changed or deleted record. The database stores only widget identity, type, placement, and dimensions.

The host is responsible for choosing the database path, supplying the widget catalog, and scheduling SQLite operations away from the UI thread. SQLite operations are synchronous; the adapter checks cancellation before executing them and returns completed value tasks.

Neither adapter is referenced by the domain or application. A Windows presentation adapter can use either implementation without changing the core.

## Validation

Install the .NET 10 SDK and run:

```sh
dotnet test WislandUI.slnx --configuration Release
```

The core is tested independently of the Windows desktop. Persistence tests use temporary databases and verify that records survive reopening, stale updates are rejected, and removal is durable.
