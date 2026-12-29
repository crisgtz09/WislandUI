using System.Drawing.Drawing2D;
using System.Drawing.Imaging.Effects;
using System.Runtime.InteropServices;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

internal static class WallpaperFrost
{
    public static Bitmap? Load(PixelBounds screen, PixelBounds widget)
    {
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"), true)!;
            var shell = (IDesktopWallpaper)Activator.CreateInstance(type)!;
            try
            {
                var position = shell.GetPosition();
                if (position is not (Position.Fill or Position.Stretch or Position.Fit or Position.Center))
                    return null;

                uint count = shell.GetMonitorDevicePathCount();
                for (uint i = 0; i < count; i++)
                {
                    string id = shell.GetMonitorDevicePathAt(i);
                    shell.GetMonitorRect(id, out var rect);
                    if (rect.Left != screen.X || rect.Top != screen.Y ||
                        rect.Right - rect.Left != screen.Width || rect.Bottom - rect.Top != screen.Height)
                        continue;

                    string file = shell.GetWallpaper(id);
                    if (string.IsNullOrWhiteSpace(file) || !Path.IsPathFullyQualified(file) ||
                        file.StartsWith(@"\\", StringComparison.Ordinal)) return null;
                    using var image = Image.FromFile(file);
                    return Crop(image, screen, widget, position, shell.GetBackgroundColor());
                }
            }
            finally
            {
                Marshal.ReleaseComObject(shell);
            }
        }
        catch (Exception error) when (error is ExternalException or ArgumentException or IOException
            or UnauthorizedAccessException or OutOfMemoryException or NotSupportedException or InvalidCastException)
        {
            return null;
        }

        return null;
    }

    internal static Bitmap Crop(Image image, PixelBounds screen, PixelBounds widget, Position position, uint background)
    {
        float sx = screen.Width / (float)image.Width;
        float sy = screen.Height / (float)image.Height;
        if (position == Position.Fill) sx = sy = Math.Max(sx, sy);
        if (position == Position.Fit) sx = sy = Math.Min(sx, sy);
        if (position == Position.Center) sx = sy = 1;

        const int margin = 12;
        int width = Math.Max(1, widget.Width / 4);
        int height = Math.Max(1, widget.Height / 4);
        float dx = width / (float)widget.Width;
        float dy = height / (float)widget.Height;
        using var padded = new Bitmap(width + 2 * margin, height + 2 * margin);
        using (var g = Graphics.FromImage(padded))
        {
            g.Clear(ColorTranslator.FromWin32((int)background));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float x = screen.X - widget.X + (screen.Width - image.Width * sx) / 2;
            float y = screen.Y - widget.Y + (screen.Height - image.Height * sy) / 2;
            g.DrawImage(image, new RectangleF(margin + x * dx, margin + y * dy,
                image.Width * sx * dx, image.Height * sy * dy));
        }
        using var blur = new BlurEffect(margin, false);
        padded.ApplyEffect(blur, new Rectangle(0, 0, padded.Width, padded.Height));
        return padded.Clone(new Rectangle(margin, margin, width, height), padded.PixelFormat);
    }

    internal enum Position { Center, Tile, Stretch, Fit, Fill, Span }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string path);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        void GetMonitorRect([MarshalAs(UnmanagedType.LPWStr)] string id, out Rect rect);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(Position position);
        Position GetPosition();
    }
}
