using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Adapters.Desktop;

public sealed class DesktopClockWidget : IDisposable
{
    public const int DefaultWidth = 260;
    public const int DefaultHeight = 152;
    private readonly IDesktopInfo desktop;
    private readonly LayeredWidgetSurface surface;
    private BatteryStatus? battery;
    private int tick;
    private bool firstFrame = true;
    private DateTimeOffset? lastTime;

    public DesktopClockWidget(IDesktopInfo desktop, WidgetPlacement placement, IReadOnlyList<DisplayInfo> displays)
    {
        this.desktop = desktop;
        var display = displays.FirstOrDefault(item => item.Id == placement.MonitorId)
            ?? displays.FirstOrDefault(item => item.IsPrimary)
            ?? displays.First();
        var work = display.WorkArea;
        double scale = ExplorerDesktopLayer.GetScale(display);
        int width = (int)Math.Clamp(Math.Round(placement.Width * scale), 1, work.Width);
        int height = (int)Math.Clamp(Math.Round(placement.Height * scale), 1, work.Height);
        int x = (int)Math.Clamp(work.X + Math.Round(placement.X * scale), work.X, (long)work.X + work.Width - width);
        int y = (int)Math.Clamp(work.Y + Math.Round(placement.Y * scale), work.Y, (long)work.Y + work.Height - height);

        var layer = ExplorerDesktopLayer.Find();
        surface = new LayeredWidgetSurface(layer, layer.ToClient(x, y), new Size(width, height));
    }

    public static WidgetPlacement DefaultPlacement(DisplayInfo display)
    {
        int available = (int)Math.Floor(display.WorkArea.Width / ExplorerDesktopLayer.GetScale(display));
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
        if (!firstFrame && lastTime is DateTimeOffset previous && previous.Date == time.Date &&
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
        graphics.ScaleTransform(bitmap.Width / (float)DefaultWidth, bitmap.Height / (float)DefaultHeight);

        var bounds = new RectangleF(1, 1, DefaultWidth - 2, DefaultHeight - 2);
        using var shape = Rounded(bounds, 22);
        using var gradient = new LinearGradientBrush(bounds, Color.FromArgb(218, 40, 56, 73),
            Color.FromArgb(194, 16, 23, 35), LinearGradientMode.ForwardDiagonal);
        graphics.FillPath(gradient, shape);
        using var outline = new Pen(Color.FromArgb(78, 233, 244, 255), 1);
        graphics.DrawPath(outline, shape);

        var culture = CultureInfo.CurrentCulture;
        using var small = new Font("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel);
        using var medium = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel);
        using var clock = new Font("Segoe UI", 51, FontStyle.Regular, GraphicsUnit.Pixel);
        using var muted = new SolidBrush(Color.FromArgb(226, 214, 230, 242));
        using var white = new SolidBrush(Color.FromArgb(255, 246, 250, 254));
        using var accent = new SolidBrush(Color.FromArgb(255, 118, 233, 195));
        using var track = new SolidBrush(Color.FromArgb(64, 255, 255, 255));
        using var right = new StringFormat { Alignment = StringAlignment.Far };
        graphics.DrawString(time.ToString("dddd", culture), medium, muted, 18, 17);
        graphics.DrawString(time.ToString("d MMM", culture), small, muted, new RectangleF(125, 17, 116, 20), right);
        bool hasBattery = battery is { IsPresent: true, Percentage: not null };
        graphics.DrawString(time.ToString("HH:mm", CultureInfo.InvariantCulture), clock, white, 13, hasBattery ? 35 : 47);

        if (hasBattery && battery?.Percentage is int percentage)
        {
            var trackRect = new RectangleF(19, 120, 166, 5);
            using var trackShape = Rounded(trackRect, 2.5f);
            graphics.FillPath(track, trackShape);
            if (percentage > 0)
            {
                var fill = new RectangleF(trackRect.X, trackRect.Y, trackRect.Width * percentage / 100f, trackRect.Height);
                using var fillShape = Rounded(fill, Math.Min(2.5f, fill.Width / 2));
                graphics.FillPath(accent, fillShape);
            }
            graphics.DrawString($"{percentage}%", medium, white, new RectangleF(188, 113, 53, 21), right);
        }

        surface.Present(bitmap, firstFrame);
        firstFrame = false;
        lastTime = time;
    }

    private static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float diameter = radius * 2;
        path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose() => surface.Dispose();
}
