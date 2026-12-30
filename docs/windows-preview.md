# Windows preview

WislandUI is a self-contained, unpackaged Windows 11 x64 application. WinUI is the application host; the desktop adapter owns the native Explorer integration and lightweight layered widget rendering. The composition root connects adapters to the application ports.

The clock is a nonactivating, click-through child of the desktop shell below the icon layer. It is excluded from the taskbar and Alt+Tab. The default layout is placed at the upper-right edge of the primary display; prior preview defaults are migrated once. The clock reads local time and refreshes battery status every thirty seconds. The persisted layout uses monitor-relative device-independent coordinates and falls back to the primary monitor.

## Try the preview

Download the Windows x64 ZIP and checksum from the [preview releases](https://github.com/crisgtz09/WislandUI/releases). Extract the complete folder and run `WislandUI.exe`. Right-click the notification-area icon to open the gallery, edit the control center, move the clock to another monitor, or exit.

Open **Centro de control → Editar** to remove a control, restore it, or change its order. The panel saves each change for the selected monitor. An empty panel retains its Edit button. Wi-Fi and Bluetooth depend on the radios and permissions Windows exposes. Brightness depends on the display's DDC/CI support.

## Build

On Windows 11 with the .NET 10 SDK:

```powershell
dotnet publish src/Host/WislandUI.Host/WislandUI.Host.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o artifacts/wislandui-win-x64
```

Run `WislandUI.exe` from its published directory. Keep the accompanying files together. The preview uses no administrator privileges and stores its database and diagnostic log under the local application data directory.

Windows Preview checks that the published process creates and retains a visible, layered, nonactivating Explorer child and exposes no top-level application window before uploading the build. The workflow uses a Windows runner; rendering on individual Windows 11 installations remains a separate validation step.
