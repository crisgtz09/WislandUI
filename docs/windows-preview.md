# Windows preview

The initial WinUI host is a self-contained, unpackaged Windows 11 x64 application. The host is intentionally outside the platform-independent solution. Its composition root supplies platform adapters to the application ports.

The clock reads local time each second and battery status every thirty seconds. Its default widget is written to the local layout database and restored at startup. The host converts monitor-relative device-independent coordinates into native pixels using the window DPI, and falls back to the primary monitor when a stored display is unavailable.

The preview uses a borderless window with Desktop Acrylic. It does not yet register widgets as a desktop layer or support layout editing. Transparency depends on the system compositor and its settings.

## Build

On Windows 11 with the .NET 10 SDK:

```powershell
dotnet publish src/Host/WislandUI.Host/WislandUI.Host.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o artifacts/wislandui-win-x64
```

Run `WislandUI.exe` from its published directory. Keep the accompanying files together. The preview uses no administrator privileges and stores its database under the local application data directory.

The Windows Preview workflow publishes a temporary build artifact. A signed installer and interactive desktop validation are separate milestones.
