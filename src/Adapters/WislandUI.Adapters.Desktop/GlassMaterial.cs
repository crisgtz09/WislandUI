using System.Drawing.Drawing2D;

namespace WislandUI.Adapters.Desktop;

internal readonly record struct GlassMaterial(bool Light, byte Opacity)
{
    public Color Ink => Light ? Color.FromArgb(26, 27, 32) : Color.White;

    public void Paint(Graphics graphics, RectangleF bounds, float radius, Bitmap? frost)
    {
        using var path = Rounded(bounds, radius);
        if (frost is not null)
        {
            using var texture = new TextureBrush(frost, WrapMode.TileFlipXY);
            texture.TranslateTransform(bounds.X, bounds.Y);
            texture.ScaleTransform(bounds.Width / frost.Width, bounds.Height / frost.Height);
            graphics.FillPath(texture, path);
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

    internal static GraphicsPath Rounded(RectangleF rect, float radius)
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

}
