using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Windows.UI.ViewManagement;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Adapters.Desktop;

public enum LiveWidgetKind { Battery, Memory, Calendar, Media }

public sealed class LiveDesktopWidget : IDisposable
{
    private readonly LiveWidgetKind kind;
    private readonly ISystemStatus source;
    private readonly Func<MediaSessionState?> media;
    private readonly LayeredWidgetSurface surface;
    private readonly Task<Bitmap?> wallpaper;
    private readonly UISettings theme = new();
    private Bitmap? frost;
    private bool loaded, first = true;
    private int tick;

    public LiveDesktopWidget(LiveWidgetKind kind, ISystemStatus source, Func<MediaSessionState?> media,
        WidgetPlacement placement, IReadOnlyList<DisplayInfo> displays, bool cleanDesktop = false)
    {
        this.kind = kind; this.source = source; this.media = media;
        var display = WidgetViewport.Find(placement.MonitorId, displays) ?? displays.FirstOrDefault(d => d.IsPrimary) ?? displays.First();
        var bounds = DesktopSurfaceLayout.ResolveWidget(placement, displays);
        var layer = ExplorerDesktopLayer.Find(cleanDesktop);
        surface = new LayeredWidgetSurface(layer, layer.ToClient(bounds.X, bounds.Y), new Size(bounds.Width, bounds.Height), $"WislandUI {kind}");
        wallpaper = Task.Run(() => WallpaperFrost.Load(display.Bounds, bounds));
    }
    public void Refresh()
    {
        bool changed = first || ++tick >= 5;
        if (!loaded && wallpaper.IsCompleted) { loaded = true; frost = wallpaper.GetAwaiter().GetResult(); changed = true; }
        if (!changed) { surface.MaintainOrder(); return; }
        tick = 0;
        SystemStatus status = new(null, null);
        if (kind is LiveWidgetKind.Battery or LiveWidgetKind.Memory)
        {
            try { status = source.Read(); } catch (System.ComponentModel.Win32Exception) { }
        }
        using var bitmap = surface.CreateBitmap();
        Draw(bitmap, kind, status, media(), DateTimeOffset.Now, theme.GetColorValue(UIColorType.Background).G > 127, frost);
        surface.Present(bitmap, first);
        first = false;
    }
    public static byte[] Preview(LiveWidgetKind kind, SystemStatus status, MediaSessionState? media, DateTimeOffset time, bool light)
    {
        using var bitmap = new Bitmap(kind == LiveWidgetKind.Media ? 328 : 157, kind == LiveWidgetKind.Media ? 120 : 157, PixelFormat.Format32bppPArgb);
        Draw(bitmap, kind, status, media, time, light, null);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }
    private static void Draw(Bitmap bitmap, LiveWidgetKind kind, SystemStatus status, MediaSessionState? media, DateTimeOffset time, bool light, Bitmap? frost)
    {
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        float w = kind == LiveWidgetKind.Media ? 328 : 157, h = kind == LiveWidgetKind.Media ? 120 : 157;
        float scale = Math.Min(bitmap.Width / w, bitmap.Height / h);
        g.TranslateTransform((bitmap.Width - w * scale) / 2, (bitmap.Height - h * scale) / 2); g.ScaleTransform(scale, scale);
        var glass = new GlassMaterial(light, frost is null ? (byte)225 : (byte)132);
        glass.Paint(g, new RectangleF(1, 1, w - 2, h - 2), 23, frost);
        using var ink = new SolidBrush(glass.Ink);
        using var muted = new SolidBrush(Color.FromArgb(170, glass.Ink));
        using var label = new Font("Segoe UI Semibold", 12, GraphicsUnit.Pixel);
        using var detail = new Font("Segoe UI", 10, GraphicsUnit.Pixel);
        using var value = new Font("Segoe UI Semibold", 26, GraphicsUnit.Pixel);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var cut = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
        if (kind == LiveWidgetKind.Calendar)
        {
            var month = new DateTime(time.Year, time.Month, 1);
            using var heading = new Font("Segoe UI Semibold", 15, GraphicsUnit.Pixel);
            g.DrawString(month.ToString("MMMM yyyy"), heading, ink, new RectangleF(11, 10, 135, 20), cut);
            string[] days = ["L", "M", "X", "J", "V", "S", "D"];
            for (int c = 0; c < 7; c++) g.DrawString(days[c], detail, muted, new RectangleF(9 + c * 20, 33, 20, 15), center);
            int offset = ((int)month.DayOfWeek + 6) % 7;
            using var accent = new SolidBrush(Color.FromArgb(58, 128, 230));
            using var white = new SolidBrush(Color.White);
            for (int day = 1; day <= DateTime.DaysInMonth(time.Year, time.Month); day++)
            {
                int i = offset + day - 1;
                var cell = new RectangleF(9 + i % 7 * 20, 49 + i / 7 * 16, 20, 16);
                if (day == time.Day) g.FillEllipse(accent, cell.X + 1, cell.Y, 18, 16);
                g.DrawString(day.ToString(), detail, day == time.Day ? white : ink, cell, center);
            }
            return;
        }
        if (kind == LiveWidgetKind.Media)
        {
            using var tile = new SolidBrush(Color.FromArgb(55, glass.Ink));
            using var shape = GlassMaterial.Rounded(new RectangleF(13, 13, 90, 94), 16);
            g.FillPath(tile, shape);
            g.DrawString("♫", value, ink, new RectangleF(13, 13, 90, 94), center);
            g.DrawString("Reproducción", label, muted, 116, 14);
            using var title = new Font("Segoe UI Semibold", 17, GraphicsUnit.Pixel);
            g.DrawString(media?.Title ?? "Sin sesión activa", title, ink, new RectangleF(116, 38, 198, 28), cut);
            g.DrawString(media?.Artist ?? "Abre tu reproductor", label, muted, new RectangleF(116, 70, 198, 20), cut);
            if (media is not null) g.DrawString(media.Playing ? "Reproduciendo" : "En pausa", detail, muted, 116, 94);
            return;
        }
        bool battery = kind == LiveWidgetKind.Battery;
        int? pct = battery ? status.Battery?.Percentage : status.Memory?.Percentage;
        if (battery && status.Battery?.IsPresent != true) pct = null;
        g.DrawString(battery ? "Batería" : "Memoria", label, ink, new RectangleF(0, 11, w, 18), center);
        var ring = new RectangleF(40, 36, 77, 77);
        using var track = new Pen(Color.FromArgb(52, glass.Ink), 7);
        g.DrawEllipse(track, ring);
        if (pct is int percent && percent > 0)
        {
            using var fill = new Pen(battery ? Color.FromArgb(50, 198, 129) : Color.FromArgb(84, 146, 242), 7) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(fill, ring, -90, Math.Clamp(percent, 0, 100) * 3.6f);
        }
        g.DrawString(pct is int p ? $"{p}%" : "—", value, ink, ring, center);
        string caption = battery ? status.Battery?.IsPresent != true ? "Sin batería" : status.Battery?.IsCharging == true ? "Cargando" : "Disponible"
            : status.Memory is { } memory ? $"{memory.UsedBytes / 1073741824d:0.#} / {memory.TotalBytes / 1073741824d:0.#} GB" : "No disponible";
        g.DrawString(caption, detail, muted, new RectangleF(8, 126, 141, 20), center);
    }
    public void Dispose()
    {
        surface.Dispose();
        if (loaded) frost?.Dispose();
        else _ = wallpaper.ContinueWith(task => task.Result?.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
    }
}

