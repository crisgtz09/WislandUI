using System.Drawing.Drawing2D;
using System.Drawing.Imaging.Effects;
using System.Runtime.InteropServices;
using System.Text;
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
                uint count = shell.GetMonitorDevicePathCount();
                var monitors = new List<(string Id, Rect Bounds)>();
                for (uint i = 0; i < count; i++)
                {
                    string id = shell.GetMonitorDevicePathAt(i);
                    shell.GetMonitorRect(id, out var rect);
                    monitors.Add((id, rect));
                }
                foreach (var (id, rect) in monitors)
                {
                    if (rect.Left != screen.X || rect.Top != screen.Y ||
                        rect.Right - rect.Left != screen.Width || rect.Bottom - rect.Top != screen.Height) continue;
                    var source = screen;
                    if (position == Position.Span)
                    {
                        int left = monitors.Min(m => m.Bounds.Left);
                        int top = monitors.Min(m => m.Bounds.Top);
                        source = new PixelBounds(left, top, monitors.Max(m => m.Bounds.Right) - left,
                            monitors.Max(m => m.Bounds.Bottom) - top);
                    }
                    var frost = LoadLocal(shell.GetWallpaper(id), source, widget, position, shell.GetBackgroundColor());
                    if (frost is not null) return frost;
                }
            }
            finally { Marshal.ReleaseComObject(shell); }
        }
        catch (Exception error) when (error is ExternalException or ArgumentException or IOException
            or UnauthorizedAccessException or OutOfMemoryException or NotSupportedException or InvalidCastException) { }

        var wallpaper = new StringBuilder(32768);
        if (SystemParametersInfo(0x0073, (uint)wallpaper.Capacity, wallpaper, 0))
        {
            var frost = LoadLocal(wallpaper.ToString(), screen, widget, Position.Fill, GetSysColor(1));
            if (frost is not null) return frost;
        }
        string cached = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Themes", "TranscodedWallpaper");
        return LoadLocal(cached, screen, widget, Position.Fill, GetSysColor(1));
    }

    private static Bitmap? LoadLocal(string file, PixelBounds screen, PixelBounds widget, Position position, uint background)
    {
        if (string.IsNullOrWhiteSpace(file) || !Path.IsPathFullyQualified(file) || file.StartsWith(@"\\", StringComparison.Ordinal)) return null;
        try
        {
            using var image = Image.FromFile(file);
            return Crop(image, screen, widget, position, background);
        }
        catch (Exception error) when (error is ExternalException or ArgumentException or IOException
            or UnauthorizedAccessException or OutOfMemoryException or NotSupportedException) { return null; }
    }

    internal static Bitmap Crop(Image image, PixelBounds screen, PixelBounds widget, Position position, uint background)
    {
        float sx = screen.Width / (float)image.Width;
        float sy = screen.Height / (float)image.Height;
        if (position is Position.Fill or Position.Span) sx = sy = Math.Max(sx, sy);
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
            if (position == Position.Tile)
            {
                using var texture = new TextureBrush(image, WrapMode.Tile);
                texture.TranslateTransform(margin + (screen.X - widget.X) * dx, margin + (screen.Y - widget.Y) * dy);
                texture.ScaleTransform(dx, dy);
                g.FillRectangle(texture, 0, 0, padded.Width, padded.Height);
            }
            else
            {
                float x = screen.X - widget.X + (screen.Width - image.Width * sx) / 2;
                float y = screen.Y - widget.Y + (screen.Height - image.Height * sy) / 2;
                g.DrawImage(image, new RectangleF(margin + x * dx, margin + y * dy,
                    image.Width * sx * dx, image.Height * sy * dy));
            }
        }
        using var blur = new BlurEffect(margin, false);
        padded.ApplyEffect(blur, new Rectangle(0, 0, padded.Width, padded.Height));
        return padded.Clone(new Rectangle(margin, margin, width, height), padded.PixelFormat);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint action, uint parameter, StringBuilder value, uint flags);
    [DllImport("user32.dll")] private static extern uint GetSysColor(int index);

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
