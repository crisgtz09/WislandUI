using WislandUI.Adapters.Desktop;
using WislandUI.Domain.Desktop;

namespace WislandUI.Desktop.Tests;

public sealed class WallpaperBackdropTests
{
    private static readonly PixelBounds Screen = new(-1920, 0, 1920, 1080);

    [Fact]
    public async Task ResizeDuringLoadDiscardsTheStaleBitmap()
    {
        var first = new PixelBounds(-1700, 20, 328, 120);
        var last = new PixelBounds(-1600, 40, 410, 150);
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stale = new Bitmap(1, 1);
        int invalidations = 0;
        using var backdrop = new WallpaperBackdrop((_, area) =>
        {
            if (area == first)
            {
                entered.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
                return stale;
            }
            return new Bitmap(area.Width, area.Height);
        }, () => invalidations++, "Resize test");
        var loading = backdrop.RequestAsync(Screen, first);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var resized = backdrop.RequestAsync(Screen, last);
        release.Set();
        await Task.WhenAll(loading, resized);
        Assert.Equal(new Size(last.Width, last.Height), backdrop.Image!.Size);
        Assert.Equal(1, invalidations);
        Assert.Throws<ArgumentException>(() => stale.Width);
    }

    [Fact]
    public async Task DisposingWhileLoadingNeverInvalidatesTheDestroyedSurface()
    {
        using var release = new ManualResetEventSlim();
        using var result = new Bitmap(1, 1);
        int invalidations = 0;
        using var backdrop = new WallpaperBackdrop((_, _) =>
        {
            if (!release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
            return result;
        }, () => invalidations++, "Dispose test");
        var pending = backdrop.RequestAsync(Screen, Screen);
        backdrop.Dispose();
        release.Set();
        await pending;
        Assert.Null(backdrop.Image);
        Assert.Equal(0, invalidations);
        Assert.Throws<ArgumentException>(() => result.Width);
    }
}
