using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

public static class ClockArtwork
{
    public static byte[] Preview(ClockFace face, DateTimeOffset time, bool light)
    {
        using var bitmap = new Bitmap(face == ClockFace.Digital ? DesktopClockWidget.DefaultWidth : SquareClock.Side,
            face == ClockFace.Digital ? DesktopClockWidget.DefaultHeight : SquareClock.Side, PixelFormat.Format32bppPArgb);
        Draw(bitmap, face, time, light, null, null);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    internal static void Draw(Bitmap bitmap, ClockFace face, DateTimeOffset time, bool light, Bitmap? frost, BatteryStatus? battery)
    {
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        int widthDip = face == ClockFace.Digital ? DesktopClockWidget.DefaultWidth : SquareClock.Side;
        int heightDip = face == ClockFace.Digital ? DesktopClockWidget.DefaultHeight : SquareClock.Side;
        float scale = Math.Min(bitmap.Width / (float)widthDip, bitmap.Height / (float)heightDip);
        graphics.TranslateTransform((bitmap.Width - widthDip * scale) / 2,
            (bitmap.Height - heightDip * scale) / 2);
        graphics.ScaleTransform(scale, scale);

        var material = new GlassMaterial(light, frost is null ? (byte)204 : (byte)122);
        material.Paint(graphics, new RectangleF(1, 1, widthDip - 2, heightDip - 2), 26, frost);
        if (face == ClockFace.Digital) DrawDigital(graphics, time, material, battery);
        else SquareClock.Draw(graphics, time, face, material);
    }

    private static void DrawDigital(Graphics graphics, DateTimeOffset time, GlassMaterial material, BatteryStatus? battery)
    {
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
    }

}
