using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

internal sealed class WallpaperBackdrop(
    Func<PixelBounds, PixelBounds, Bitmap?> load,
    Action invalidate,
    string surface) : IDisposable
{
    private (PixelBounds Screen, PixelBounds Area)? requested;
    private Task pending = Task.CompletedTask;
    private bool disposed;
    internal Bitmap? Image { get; private set; }

    // Request and Dispose run on the UI thread. Only the new bitmap is owned by the worker.
    internal Task RequestAsync(PixelBounds screen, PixelBounds area)
    {
        if (disposed) return Task.CompletedTask;
        requested = (screen, area);
        if (pending.IsCompleted) pending = LoadAsync();
        return pending;
    }

    private async Task LoadAsync()
    {
        while (requested is { } target && !disposed)
        {
            requested = null;
            Bitmap? next = null;
            try { next = await Task.Run(() => load(target.Screen, target.Area)); }
            catch (Exception error) { PaintDiagnostics.Record(surface + " wallpaper", error); }
            if (disposed || (requested is { } latest && latest != target))
            {
                next?.Dispose();
                continue;
            }
            requested = null;
            var previous = Image;
            Image = next;
            previous?.Dispose();
            invalidate();
        }
    }

    public void Dispose()
    {
        disposed = true;
        requested = null;
        Image?.Dispose();
        Image = null;
    }
}
