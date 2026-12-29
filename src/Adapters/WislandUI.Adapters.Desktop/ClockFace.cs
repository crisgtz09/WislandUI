using System.Drawing.Drawing2D;
using System.Globalization;

namespace WislandUI.Adapters.Desktop;

public enum ClockFace { Digital, Analog, Vertical }

internal static class SquareClock
{
    public const int Side = 157;

    public static void Draw(Graphics g, DateTimeOffset time, ClockFace face, GlassMaterial material)
    {
        const float center = Side / 2f;
        if (face == ClockFace.Vertical)
        {
            using var digits = new Font("Segoe UI", 66, FontStyle.Bold, GraphicsUnit.Pixel);
            using var ink = new SolidBrush(material.Ink);
            using var blue = new SolidBrush(material.Light ? Color.FromArgb(0, 100, 144) : Color.FromArgb(100, 210, 255));
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(time.ToString("HH", CultureInfo.InvariantCulture), digits, ink, center, 43, format);
            g.DrawString(time.ToString("mm", CultureInfo.InvariantCulture), digits, blue, center, 111, format);
            return;
        }

        void Stroke(float degrees, float start, float end, float width, Color color)
        {
            float angle = degrees * MathF.PI / 180;
            PointF At(float r) => new(center + MathF.Sin(angle) * r, center - MathF.Cos(angle) * r);
            using var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, At(start), At(end));
        }

        for (int hour = 0; hour < 12; hour++)
        {
            bool quarter = hour % 3 == 0;
            Stroke(hour * 30, quarter ? 58 : 63, 67, 3, Color.FromArgb(quarter ? 230 : 102, material.Ink));
        }
        Stroke(time.Hour % 12 * 30 + time.Minute / 2f, -5, 36, 6, material.Ink);
        Stroke(time.Minute * 6, -5, 54, 4, material.Ink);
        Stroke(time.Second * 6, -6, 60, 1.6f, Color.FromArgb(255, 159, 10));
        using var hub = new SolidBrush(Color.FromArgb(255, 159, 10));
        g.FillEllipse(hub, center - 4.5f, center - 4.5f, 9, 9);
    }
}
