using System.Drawing.Imaging;
using Windows.UI.ViewManagement;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Adapters.Desktop;

public sealed class SystemStatusWidget : IDisposable
{
    private readonly ISystemStatus source;
    private readonly LayeredWidgetSurface surface;
    private readonly Task<Bitmap?> wallpaper;
    private readonly UISettings theme = new();
    private Bitmap? frost;
    private bool loaded;
    private bool first = true;
    private bool light;
    private int ticks;
    private SystemStatus data = new(null, null);

    public SystemStatusWidget(ISystemStatus source, WidgetPlacement placement, IReadOnlyList<DisplayInfo> displays, bool cleanDesktop = false)
    {
        this.source = source;
        var display = WidgetViewport.Find(placement.MonitorId, displays) ?? displays.FirstOrDefault(d => d.IsPrimary) ?? displays.First();
        var bounds = DesktopSurfaceLayout.ResolveWidget(placement, displays);
        var layer = ExplorerDesktopLayer.Find(cleanDesktop);
        surface = new LayeredWidgetSurface(layer, layer.ToClient(bounds.X, bounds.Y), new Size(bounds.Width, bounds.Height), "WislandUI System Status");
        wallpaper = Task.Run(() => WallpaperFrost.Load(display.Bounds, bounds));
    }

    public void Refresh()
    {
        bool changed = first;
        if (first || ++ticks >= 5)
        {
            ticks = 0;
            SystemStatus next;
            try { next = source.Read(); }
            catch (System.ComponentModel.Win32Exception) { next = new(null, null); }
            changed |= next != data;
            data = next;
        }
        if (!loaded && wallpaper.IsCompleted)
        {
            loaded = true;
            frost = wallpaper.GetAwaiter().GetResult();
            changed = true;
        }
        bool currentTheme = theme.GetColorValue(UIColorType.Background).G > 127;
        changed |= light != currentTheme;
        light = currentTheme;
        if (!changed) { surface.MaintainOrder(); return; }
        using var bitmap = surface.CreateBitmap();
        SystemStatusArtwork.Draw(bitmap, data, light, frost);
        surface.Present(bitmap, first);
        first = false;
    }

    public void Capture(string directory)
    {
        Directory.CreateDirectory(directory);
        if (!loaded)
        {
            frost = wallpaper.GetAwaiter().GetResult();
            loaded = true;
        }
        using var bitmap = surface.CreateBitmap();
        SystemStatusArtwork.Draw(bitmap, data, light, frost);
        bitmap.Save(Path.Combine(directory, "system-status.png"), ImageFormat.Png);
    }

    public void Dispose()
    {
        surface.Dispose();
        if (loaded) frost?.Dispose();
        else _ = wallpaper.ContinueWith(task => task.Result?.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
    }
}

