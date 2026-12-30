using System.Drawing;
using WislandUI.Adapters.Desktop;
using WislandUI.Domain.Desktop;

namespace WislandUI.Desktop.Tests;

public sealed class SystemStatusArtworkTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RendersRealStatusAndTransparentCorners(bool light)
    {
        var status = new SystemStatus(new BatteryStatus(true, false, false, 47), new MemoryStatus(16UL << 30, 8UL << 30));
        using var stream = new MemoryStream(SystemStatusArtwork.Preview(status, light));
        using var bitmap = new Bitmap(stream);
        Assert.Equal(328, bitmap.Width);
        Assert.Equal(114, bitmap.Height);
        Assert.Equal(0, bitmap.GetPixel(0, 0).A);
        Assert.True(bitmap.GetPixel(164, 57).A > 0);
    }
}
