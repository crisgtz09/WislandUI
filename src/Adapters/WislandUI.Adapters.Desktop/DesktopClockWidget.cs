using Windows.UI.ViewManagement;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Adapters.Desktop;

public sealed class DesktopClockWidget : IDisposable
{
    public const int DefaultWidth = 328;
    public const int DefaultHeight = 120;
    private readonly UISettings settings = new();
    private readonly IDesktopInfo desktop;
    private readonly LayeredWidgetSurface surface;
    private readonly Task<Bitmap?> wallpaper;
    private Bitmap? frost;
    private bool loaded;
    private readonly ClockFace face;
    private BatteryStatus? battery;
    private int tick;
    private bool firstFrame = true;
    private DateTimeOffset? lastTime;

    public DesktopClockWidget(IDesktopInfo desktop, WidgetPlacement placement, IReadOnlyList<DisplayInfo> displays,
        ClockFace face = ClockFace.Digital)
    {
        this.desktop = desktop;
        this.face = face;
        var bounds = WidgetViewport.Resolve(placement, displays);
        var layer = ExplorerDesktopLayer.Find();
        surface = new LayeredWidgetSurface(layer, layer.ToClient(bounds.X, bounds.Y),
            new Size(bounds.Width, bounds.Height));
        var screen = displays.First(d => d.Bounds.X <= bounds.X && d.Bounds.Y <= bounds.Y &&
            bounds.X < (long)d.Bounds.X + d.Bounds.Width && bounds.Y < (long)d.Bounds.Y + d.Bounds.Height).Bounds;
        wallpaper = Task.Run(() => WallpaperFrost.Load(screen, bounds));
    }

    public static WidgetPlacement DefaultPlacement(DisplayInfo display)
    {
        int available = (int)Math.Floor(display.WorkArea.Width / display.Scale);
        return new WidgetPlacement(display.Id, Math.Max(0, available - DefaultWidth - 24), 24, DefaultWidth, DefaultHeight);
    }

    public void Refresh()
    {
        var previousBattery = battery;
        if (face == ClockFace.Digital && (firstFrame || ++tick >= 30))
        {
            tick = 0;
            try { battery = desktop.GetBatteryStatus(); }
            catch (System.ComponentModel.Win32Exception) { battery = null; }
        }

        var time = desktop.GetLocalTime();
        bool changed = !loaded && wallpaper.IsCompleted;
        if (changed)
        {
            loaded = true;
            frost = wallpaper.GetAwaiter().GetResult();
        }
        if (face != ClockFace.Analog && !changed && !firstFrame && lastTime is DateTimeOffset previous && previous.Date == time.Date &&
            previous.Hour == time.Hour && previous.Minute == time.Minute && Equals(previousBattery, battery))
        {
            surface.MaintainOrder();
            return;
        }

        using var bitmap = surface.CreateBitmap();
        ClockArtwork.Draw(bitmap, face, time, settings.GetColorValue(UIColorType.Background).G > 127, frost, battery);
        surface.Present(bitmap, firstFrame);
        firstFrame = false;
        lastTime = time;
    }

    public void Dispose()
    {
        surface.Dispose();
        if (loaded) frost?.Dispose();
        else _ = wallpaper.ContinueWith(task => task.Result?.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
    }
}
