using System.Drawing.Drawing2D;

namespace WislandUI.Adapters.Desktop;

internal readonly record struct GlassMaterial(bool Light, byte Opacity)
{
    public Color Ink => Light ? Color.FromArgb(26, 27, 32) : Color.White;

    public void Paint(Graphics graphics, RectangleF bounds, float radius, Bitmap? frost)
    {
        if (!Valid(bounds)) return;
        using var path = Rounded(bounds, radius);
        if (frost is not null)
        {
            try
            {
                using var texture = new TextureBrush(frost, WrapMode.TileFlipXY);
                texture.TranslateTransform(bounds.X, bounds.Y);
                texture.ScaleTransform(bounds.Width / frost.Width, bounds.Height / frost.Height);
                graphics.FillPath(texture, path);
            }
            catch (Exception error) when (PaintDiagnostics.IsRecoverable(error))
            {
                PaintDiagnostics.Record("Glass texture", error);
            }
        }
        using var tint = new SolidBrush(Color.FromArgb(Opacity,
            Light ? Color.FromArgb(249, 249, 252) : Color.FromArgb(23, 24, 30)));
        graphics.FillPath(tint, path);
        using var light = new LinearGradientBrush(bounds, Color.White, Color.Transparent, 32f)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = [0, .38f, .62f, 1],
                Colors = [Color.FromArgb(150, Color.White), Color.FromArgb(18, Color.White),
                    Color.FromArgb(12, Color.White), Color.FromArgb(96, Color.White)]
            }
        };
        using var edge = new Pen(light, 1);
        graphics.DrawPath(edge, path);
    }

    private static bool Valid(RectangleF bounds) => float.IsFinite(bounds.X) && float.IsFinite(bounds.Y)
        && float.IsFinite(bounds.Width) && float.IsFinite(bounds.Height) && bounds.Width > 0 && bounds.Height > 0;

    internal static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        if (!Valid(rect)) return path;
        radius = float.IsFinite(radius) ? Math.Clamp(radius, 0, Math.Min(rect.Width, rect.Height) / 2f) : 0;
        if (radius < .5f)
        {
            path.AddRectangle(rect);
            return path;
        }
        float diameter = radius * 2;
        path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

}

