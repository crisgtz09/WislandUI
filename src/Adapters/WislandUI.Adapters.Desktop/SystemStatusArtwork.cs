using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

public static class SystemStatusArtwork
{
    public const int Width = 328;
    public const int Height = 114;

    public static byte[] Preview(SystemStatus status, bool light)
    {
        using var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        Draw(bitmap, status, light, null);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    internal static void Draw(Bitmap bitmap, SystemStatus status, bool light, Bitmap? frost)
    {
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float scale = Math.Min(bitmap.Width / (float)Width, bitmap.Height / (float)Height);
        g.TranslateTransform((bitmap.Width - Width * scale) / 2, (bitmap.Height - Height * scale) / 2);
        g.ScaleTransform(scale, scale);
        var material = new GlassMaterial(light, frost is null ? (byte)218 : (byte)105);
        material.Paint(g, new RectangleF(1, 1, Width - 2, Height - 2), 22, frost);
        using var ink = new SolidBrush(material.Ink);
        using var muted = new SolidBrush(Color.FromArgb(175, material.Ink));
        using var label = new Font("Segoe UI Semibold", 12, GraphicsUnit.Pixel);
        using var value = new Font("Segoe UI Semibold", 24, GraphicsUnit.Pixel);
        using var detail = new Font("Segoe UI", 10, GraphicsUnit.Pixel);
        using var line = new Pen(Color.FromArgb(48, material.Ink));
        g.DrawLine(line, 162, 17, 162, 97);
        g.DrawString("Batería", label, ink, 17, 13);
        var battery = status.Battery;
        Color batteryColor = battery?.Percentage is int pct && pct <= 20
            ? Color.FromArgb(237, 98, 88) : Color.FromArgb(57, 210, 139);
        DrawRing(g, new RectangleF(17, 39, 58, 58), battery?.IsPresent == true ? battery.Percentage : null, material.Ink, batteryColor);
        string batteryText = battery?.Percentage is int p ? $"{p}%" : "—";
        g.DrawString(batteryText, value, ink, 83, 39);
        string power = battery?.IsPresent == false ? "Sin batería" :
            battery?.IsCharging == true ? "Cargando" : battery?.IsConnectedToAc == true ? "Conectada" :
            battery?.IsPresent == true ? "Batería" : "No disponible";
        g.DrawString(power, detail, muted, 83, 74);

        g.DrawString("Memoria", label, ink, 176, 13);
        var memory = status.Memory;
        DrawRing(g, new RectangleF(176, 39, 58, 58), memory?.Percentage, material.Ink, Color.FromArgb(100, 160, 255));
        g.DrawString(memory is null ? "—" : $"{memory.Percentage}%", value, ink, 240, 39);
        g.DrawString(memory is null ? "No disponible" : $"{memory.UsedBytes / 1073741824d:0.#}/{memory.TotalBytes / 1073741824d:0.#} GB",
            detail, muted, 240, 74);
    }

    private static void DrawRing(Graphics g, RectangleF bounds, int? percentage, Color ink, Color accent)
    {
        using var track = new Pen(Color.FromArgb(55, ink), 6);
        g.DrawEllipse(track, bounds);
        if (percentage is not > 0) return;
        using var fill = new Pen(accent, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(fill, bounds, -90, percentage.Value * 3.6f);
    }
}
