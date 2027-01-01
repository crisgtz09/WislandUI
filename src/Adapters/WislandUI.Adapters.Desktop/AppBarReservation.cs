using System.Runtime.InteropServices;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

internal sealed class AppBarReservation : IDisposable
{
    internal static readonly uint Callback = RegisterWindowMessage("WislandUI.AppBar.Position");
    internal static readonly uint Restart = RegisterWindowMessage("TaskbarCreated");
    private readonly nint handle;
    private readonly PixelBounds screen;
    private readonly uint edge;
    private readonly int thickness;
    private readonly Action<Rectangle> place;
    private bool registered;
    internal Rectangle? Bounds { get; private set; }

    internal AppBarReservation(nint handle, PixelBounds screen, bool bottom, int thickness, Action<Rectangle> place)
    {
        this.handle = handle;
        this.screen = screen;
        edge = bottom ? 3u : 1u;
        this.thickness = thickness;
        this.place = place;
        Register();
    }
    private Data Create() => new() { Size = (uint)Marshal.SizeOf<Data>(), Window = handle, Edge = edge, Message = Callback };
    private void Register()
    {
        var data = Create();
        registered = Callback != 0 && SHAppBarMessage(0, ref data) != 0;
        if (registered) Reposition();
    }
    internal void Reconnect() { registered = false; Bounds = null; Register(); }
    internal void Reposition()
    {
        if (!registered) return;
        var data = Create();
        data.Left = screen.X; data.Top = screen.Y;
        data.Right = screen.X + screen.Width; data.Bottom = screen.Y + screen.Height;
        if (SHAppBarMessage(2, ref data) == 0) return;
        if (edge == 1) data.Bottom = Math.Min(data.Bottom, data.Top + thickness);
        else data.Top = Math.Max(data.Top, data.Bottom - thickness);
        var rect = Rectangle.FromLTRB(data.Left, data.Top, data.Right, data.Bottom);
        if (rect.Width <= 0 || rect.Height <= 0 || rect == Bounds) return;
        if (SHAppBarMessage(3, ref data) == 0) return;
        rect = Rectangle.FromLTRB(data.Left, data.Top, data.Right, data.Bottom);
        if (rect.Width <= 0 || rect.Height <= 0) return;
        Bounds = rect;
        place(rect);
    }
    public void Dispose()
    {
        if (!registered) return;
        registered = false;
        var data = Create();
        SHAppBarMessage(1, ref data);
        Bounds = null;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Data
    {
        public uint Size; public nint Window; public uint Message, Edge;
        public int Left, Top, Right, Bottom; public nint Param;
    }
    [DllImport("shell32.dll")] private static extern nuint SHAppBarMessage(uint message, ref Data data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
}
