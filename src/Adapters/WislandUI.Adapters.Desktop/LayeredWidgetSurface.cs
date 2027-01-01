using System.ComponentModel;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WislandUI.Adapters.Desktop;

internal sealed class LayeredWidgetSurface : NativeWindow, IDisposable
{
    private readonly ExplorerDesktopLayer layer;
    private readonly Point position;
    private readonly Size size;

    public LayeredWidgetSurface(ExplorerDesktopLayer layer, Point position, Size size, string title = "WislandUI Desktop Clock")
    {
        this.layer = layer;
        this.position = position;
        this.size = size;
        CreateHandle(new CreateParams
        {
            Caption = title,
            Parent = layer.Parent,
            Style = 0x40000000 | 0x04000000,
            ExStyle = 0x00080000 | 0x08000000 | 0x00000080 | 0x00000020,
            X = position.X,
            Y = position.Y,
            Width = size.Width,
            Height = size.Height
        });
    }

    public Bitmap CreateBitmap() => new(size.Width, size.Height, PixelFormat.Format32bppPArgb);

    public void Present(Bitmap bitmap, bool firstFrame)
    {
        if (Handle == IntPtr.Zero)
        {
            throw new InvalidOperationException("The desktop widget window is unavailable.");
        }

        var screen = GetDC(IntPtr.Zero);
        if (screen == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        IntPtr memory = IntPtr.Zero, image = IntPtr.Zero, previous = IntPtr.Zero;
        try
        {
            memory = CreateCompatibleDC(screen);
            if (memory == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            image = bitmap.GetHbitmap(Color.FromArgb(0));
            previous = SelectObject(memory, image);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            var dimensions = new NativeSize(bitmap.Width, bitmap.Height);
            var origin = new NativePoint { X = 0, Y = 0 };
            var blend = new BlendFunction { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            if (!UpdateLayeredWindow(Handle, screen, IntPtr.Zero, ref dimensions, memory, ref origin, 0, ref blend, 2))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
        finally
        {
            if (previous != IntPtr.Zero && previous != new IntPtr(-1)) SelectObject(memory, previous);
            if (image != IntPtr.Zero) DeleteObject(image);
            if (memory != IntPtr.Zero) DeleteDC(memory);
            ReleaseDC(IntPtr.Zero, screen);
        }

        if (firstFrame) layer.Show(Handle, position, size);
        else layer.MaintainOrder(Handle);
    }

    public void MaintainOrder() => layer.MaintainOrder(Handle);

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0084)
        {
            message.Result = new IntPtr(-1);
            return;
        }
        if (message.Msg == 0x0021)
        {
            message.Result = new IntPtr(3);
            return;
        }
        base.WndProc(ref message);
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero) DestroyHandle();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize(int width, int height)
    {
        public int Width = width;
        public int Height = height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr window, IntPtr dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destinationDc, IntPtr destination,
        ref NativeSize size, IntPtr sourceDc, ref NativePoint source, uint key, ref BlendFunction blend, uint flags);
}
