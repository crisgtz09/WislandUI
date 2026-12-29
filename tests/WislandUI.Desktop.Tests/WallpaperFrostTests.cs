using WislandUI.Adapters.Desktop;
using WislandUI.Domain.Desktop;

namespace WislandUI.Desktop.Tests;

public sealed class WallpaperFrostTests
{
    [Fact]
    public void FillCropsRelativeToNegativeMonitorOriginAndBlursTheSeam()
    {
        using var source = new Bitmap(800, 200);
        using (var g = Graphics.FromImage(source))
        {
            g.Clear(Color.Red);
            g.FillRectangle(Brushes.Blue, 400, 0, 400, 200);
        }

        var monitor = new PixelBounds(-600, -100, 600, 300);
        using var frost = WallpaperFrost.Crop(source, monitor, new(-400, 0, 200, 100),
            WallpaperFrost.Position.Fill, 0);
        Assert.True(frost.GetPixel(2, 12).R > 230);
        Assert.True(frost.GetPixel(47, 12).B > 230);
        Assert.InRange((int)frost.GetPixel(25, 12).B, 20, 235);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MaterialPreservesTransparentCornersAndTintsCenter(bool light)
    {
        using var source = new Bitmap(82, 30);
        using (var g = Graphics.FromImage(source)) g.Clear(Color.Blue);
        using var result = new Bitmap(328, 120);
        using (var g = Graphics.FromImage(result))
            new GlassMaterial(light, 122).Paint(g, new(1, 1, 326, 118), 26, source);

        Assert.Equal(0, (int)result.GetPixel(0, 0).A);
        var center = result.GetPixel(164, 60);
        Assert.Equal(255, (int)center.A);
        Assert.True(center.B > center.R);
        Assert.Equal(light, center.R > 80);
    }
}
