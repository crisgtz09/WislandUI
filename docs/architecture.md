# Widget foundation

The domain owns widget identity, dimensions, and placement. A placement stores monitor identity, position, and dimensions in device-independent pixels. Platform adapters must translate these coordinates to their native coordinate system.

The application exposes the layout through `IWidgetLayout`. Catalog and storage are outbound ports. Storage replacements use an expected instance as a concurrency check so that concurrent operations do not silently overwrite a newer layout.

The memory adapter provides a process-local implementation of both outbound ports. It does not persist data across restarts. A persistent adapter and Windows presentation adapter can replace it without changing the core.

## Validation

Install the .NET 10 SDK and run:

```sh
dotnet test WislandUI.slnx --configuration Release
```

The core is tested independently of the Windows desktop.
