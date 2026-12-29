using WislandUI.Adapters.Desktop;

namespace WislandUI.Desktop.Tests;

public sealed class ClockFaceTests
{
    [Fact]
    public void AnalogSecondHandPointsRightAtFifteenSeconds()
    {
        using var bitmap = Render(ClockFace.Analog, 15);
        var hand = bitmap.GetPixel(125, 78);
        Assert.True(hand.R > hand.G && hand.G > hand.B);
        Assert.Equal(0, (int)bitmap.GetPixel(31, 78).A);
    }

    [Fact]
    public void VerticalFaceShowsTwoDistinctRows()
    {
        using var bitmap = Render(ClockFace.Vertical, 0);
        bool top = false, bottom = false;
        for (int x = 0; x < bitmap.Width; x++)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A < 200) continue;
                if (y < 70 && pixel.R == pixel.B) top = true;
                if (y > 85 && pixel.R < pixel.B) bottom = true;
            }
        }
        Assert.True(top);
        Assert.True(bottom);
    }

    private static Bitmap Render(ClockFace face, int second)
    {
        var bitmap = new Bitmap(SquareClock.Side, SquareClock.Side);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        SquareClock.Draw(g, new DateTimeOffset(2026, 1, 1, 0, 0, second, TimeSpan.Zero),
            face, new GlassMaterial(false, 122));
        return bitmap;
    }
}
