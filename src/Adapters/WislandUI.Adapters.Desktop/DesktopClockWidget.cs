using Windows.UI.ViewManagement;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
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
    private BatteryStatus? battery;
    private int tick;
    private bool firstFrame = true;
    private DateTimeOffset? lastTime;

    public DesktopClockWidget(IDesktopInfo desktop, WidgetPlacement placement, IReadOnlyList<DisplayInfo> displays)
    {
        this.desktop = desktop;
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
        if (firstFrame || ++tick >= 30)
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
        if (!changed && !firstFrame && lastTime is DateTimeOffset previous && previous.Date == time.Date &&
            previous.Hour == time.Hour && previous.Minute == time.Minute && Equals(previousBattery, battery))
        {
            surface.MaintainOrder();
            return;
        }

        using var bitmap = surface.CreateBitmap();
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float scale = Math.Min(bitmap.Width / (float)DefaultWidth, bitmap.Height / (float)DefaultHeight);
        graphics.TranslateTransform((bitmap.Width - DefaultWidth * scale) / 2,
            (bitmap.Height - DefaultHeight * scale) / 2);
        graphics.ScaleTransform(scale, scale);

        var material = new GlassMaterial(settings.GetColorValue(UIColorType.Background).G > 127, frost is null ? (byte)204 : (byte)122);
        material.Paint(graphics, new RectangleF(1, 1, DefaultWidth - 2, DefaultHeight - 2), 26, frost);
        using var dateFont = new Font("Segoe UI Semibold", 14, GraphicsUnit.Pixel);
        using var clock = new Font("Segoe UI Light", 62, GraphicsUnit.Pixel);
        using var label = new Font("Segoe UI Semibold", 12, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(material.Ink);
        using var coral = new SolidBrush(material.Light ? Color.FromArgb(176, 42, 36) : Color.FromArgb(255, 105, 97));
        using var line = new StringFormat(StringFormat.GenericTypographic)
        {
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        CultureInfo culture = CultureInfo.CurrentCulture;
        string pattern = culture.TwoLetterISOLanguageName == "es" ? "dddd d 'de' MMMM" : "dddd, MMMM d";
        graphics.DrawString(time.ToString(pattern, culture), dateFont, coral, new RectangleF(20, 12, 288, 22), line);
        graphics.DrawString(time.ToString("H:mm", culture), clock, ink, 18, 34, line);

        if (battery is { IsPresent: true, Percentage: int percentage })
        {
            using var track = new SolidBrush(Color.FromArgb(55, material.Ink));
            using var bar = GlassMaterial.Rounded(new RectangleF(240, 83, 64, 5), 2.5f);
            graphics.FillPath(track, bar);
            if (percentage > 0)
            {
                float width = 64 * percentage / 100f;
                using var fill = GlassMaterial.Rounded(new RectangleF(240, 83, width, 5), Math.Min(width / 2, 2.5f));
                graphics.FillPath(ink, fill);
            }
            line.Alignment = StringAlignment.Far;
            graphics.DrawString($"{percentage}%", label, ink, new RectangleF(240, 61, 64, 20), line);
        }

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
