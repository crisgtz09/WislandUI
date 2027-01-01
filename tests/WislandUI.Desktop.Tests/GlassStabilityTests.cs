using System.Drawing;
using System.Drawing.Imaging;
using WislandUI.Adapters.Desktop;
using WislandUI.Domain.Desktop;

namespace WislandUI.Desktop.Tests;

public sealed class GlassStabilityTests
{
    [Theory]
    [InlineData(1, 1, 24)]
    [InlineData(2, 2, 24)]
    [InlineData(120, 4, 30)]
    [InlineData(320, 100, 0)]
    [InlineData(0, 10, 24)]
    public void SmallAndTransientBoundsDoNotThrow(int width, int height, int radius)
    {
        using var bitmap = new Bitmap(400, 150, PixelFormat.Format32bppPArgb);
        using var graphics = Graphics.FromImage(bitmap);
        var material = new GlassMaterial(false, 220);
        material.Paint(graphics, new RectangleF(0, 0, width, height), radius, null);
        using var path = GlassMaterial.Rounded(new RectangleF(0, 0, width, height), radius);
        Assert.Equal(width > 0 && height > 0, path.PointCount > 0);
    }

    [Theory]
    [InlineData(96)]
    [InlineData(120)]
    [InlineData(144)]
    [InlineData(192)]
    public void ClockSurvivesRepeatedScaledPaints(int dpi)
    {
        using var frost = new Bitmap(40, 20);
        foreach (var face in new[] { ClockFace.Digital, ClockFace.Analog, ClockFace.Vertical })
        {
            for (int i = 0; i < 20; i++)
            {
                int width = (face == ClockFace.Digital ? 328 : 157) * dpi / 96 + i;
                int height = (face == ClockFace.Digital ? 120 : 157) * dpi / 96 + i;
                using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                ClockArtwork.Draw(bitmap, face, DateTimeOffset.Now, i % 2 == 0, frost, new BatteryStatus(true, false, false, 100));
                Assert.True(bitmap.GetPixel(width / 2, height / 2).A > 0);
            }
        }
    }
}
