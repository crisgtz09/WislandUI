# Windows preview

WislandUI is a self-contained, unpackaged Windows 11 x64 application. WinUI is the application host; the desktop adapter owns the native Explorer integration and lightweight layered widget rendering. The composition root connects adapters to the application ports.

The clock is a nonactivating, click-through child of the desktop shell below the icon layer. It is excluded from the taskbar and Alt+Tab. The default layout is placed at the upper-right edge of the primary display; prior preview defaults are migrated once. The clock reads local time and refreshes battery status every thirty seconds. The persisted layout uses monitor-relative device-independent coordinates and falls back to the primary monitor.

Right-click the WislandUI notification-area icon and select Salir de WislandUI to exit. The desktop adapter relies on Explorer shell internals and does not display a floating fallback if a suitable layer cannot be found. The current preview does not restore the widget after Explorer restarts. Its surface uses per-pixel translucency, not wallpaper blur; widget editing and interactive system controls are separate milestones.

## Build

On Windows 11 with the .NET 10 SDK:

```powershell
dotnet publish src/Host/WislandUI.Host/WislandUI.Host.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o artifacts/wislandui-win-x64
```

Run `WislandUI.exe` from its published directory. Keep the accompanying files together. The preview uses no administrator privileges and stores its database and diagnostic log under the local application data directory.

Windows Preview checks that the published process creates and retains a visible, layered, nonactivating Explorer child and exposes no top-level application window before uploading the build. The workflow uses a Windows runner; rendering on individual Windows 11 installations remains a separate validation step.
