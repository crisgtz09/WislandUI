using System.Drawing.Drawing2D;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Adapters.Desktop;

internal sealed class DesktopEditSurface : Form
{
    private readonly global::Windows.UI.ViewManagement.UISettings theme = new();
    private readonly Action<bool> dragState;
    private readonly Action<WidgetPlacement> dropped;
    private readonly Action finish;
    private readonly Func<IReadOnlyList<DisplayInfo>> displays;
    private Point anchor;
    private Rectangle start;
    private bool resizing;
    private bool moving;
    private ClockFace face;
    private DisplayInfo display;
    private double aspect;
    private Bitmap? frost;
    private bool light;

    public DesktopEditSurface(DisplayInfo display, Func<IReadOnlyList<DisplayInfo>> displays,
        Action<bool> dragState, Action<WidgetPlacement> dropped, Action finish)
    {
        this.display = display;
        light = theme.GetColorValue(global::Windows.UI.ViewManagement.UIColorType.Background).G > 127;
        this.displays = displays;
        this.dragState = dragState;
        this.dropped = dropped;
        this.finish = finish;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        Text = "WislandUI - Editor de reloj";
        DoubleBuffered = true;
        BackColor = Color.FromArgb(34, 36, 43);
        Cursor = Cursors.SizeAll;
        KeyPreview = true;
    }

    public void SetWidget(ClockFace selected, WidgetPlacement placement, DisplayInfo monitor)
    {
        face = selected;
        display = monitor;
        aspect = placement.Height / (double)placement.Width;
        var area = DesktopSurfaceLayout.ResolveWidget(placement, [monitor]);
        Bounds = new Rectangle(area.X, area.Y, area.Width, area.Height);
        var next = WallpaperFrost.Load(monitor.Bounds, area);
        if (IsDisposed || Disposing) { next?.Dispose(); return; }
        var previous = frost;
        frost = next;
        previous?.Dispose();
        light = theme.GetColorValue(global::Windows.UI.ViewManagement.UIColorType.Background).G > 127;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width < 2 || ClientSize.Height < 2) return;
        using var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height);
        try { ClockArtwork.Draw(bitmap, face, DateTimeOffset.Now, light, frost, null); }
        catch (Exception error) when (PaintDiagnostics.IsRecoverable(error))
        {
            PaintDiagnostics.Record("Clock editor", error);
            try { ClockArtwork.Draw(bitmap, face, DateTimeOffset.Now, light, null, null); }
            catch (Exception fallback) when (PaintDiagnostics.IsRecoverable(fallback))
            {
                PaintDiagnostics.Record("Clock editor fallback", fallback);
                return;
            }
        }
        e.Graphics.DrawImageUnscaled(bitmap, 0, 0);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int grip = Grip;
        using var handle = new SolidBrush(Color.FromArgb(210, 51, 56, 64));
        e.Graphics.FillEllipse(handle, Width - grip, Height - grip, grip, grip);
        TextRenderer.DrawText(e.Graphics, "↘", Font, new Rectangle(Width - grip, Height - grip, grip, grip),
            Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private int Grip => Math.Max(16, (int)Math.Round(28 * display.Scale));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        anchor = Cursor.Position;
        start = Bounds;
        resizing = e.X >= Width - Grip && e.Y >= Height - Grip;
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!Capture) return;
        var position = Cursor.Position;
        int dx = position.X - anchor.X, dy = position.Y - anchor.Y;
        if (!moving && Math.Abs(dx) + Math.Abs(dy) < 5 * display.Scale) return;
        if (!moving) { moving = true; dragState(true); }
        var monitors = displays();
        var monitor = monitors.FirstOrDefault(d => new Rectangle(d.Bounds.X, d.Bounds.Y, d.Bounds.Width, d.Bounds.Height).Contains(position)) ?? display;
        if (resizing)
        {
            int basis = face == ClockFace.Digital ? 328 : 157;
            int minimum = face == ClockFace.Digital ? Math.Max(220, (int)Math.Ceiling(100 / aspect)) : 100;
            int dip = Math.Clamp((int)Math.Round((start.Width + dx) / display.Scale), minimum, Math.Max(minimum, basis * 2));
            if (Math.Abs(dip - basis) <= 14) dip = basis;
            var content = DesktopSurfaceLayout.ContentArea(display);
            Size = new Size(Math.Max(1, Math.Min(content.X + content.Width - Left, (int)Math.Round(dip * display.Scale))), Math.Max(1, Math.Min(content.Y + content.Height - Top, (int)Math.Round(dip * aspect * display.Scale))));
        }
        else
        {
            var work = DesktopSurfaceLayout.ContentArea(monitor);
            int w = Math.Min(work.Width, (int)Math.Round(start.Width * monitor.Scale / display.Scale));
            int h = Math.Min(work.Height, (int)Math.Round(start.Height * monitor.Scale / display.Scale));
            int x = start.X + dx, y = start.Y + dy;
            int margin = (int)Math.Round(24 * monitor.Scale);
            int tolerance = (int)Math.Round(14 * monitor.Scale);
            int Snap(int value, params int[] points)
            {
                int nearest = points.MinBy(p => Math.Abs((long)value - p));
                return Math.Abs((long)nearest - value) <= tolerance ? nearest : value;
            }
            x = Snap(x, work.X + margin, work.X + work.Width - w - margin, work.X + (work.Width - w) / 2);
            y = Snap(y, work.Y + (int)Math.Round(4 * monitor.Scale));
            Bounds = new Rectangle(Math.Clamp(x, work.X, work.X + Math.Max(0, work.Width - w)),
                Math.Clamp(y, work.Y, work.Y + Math.Max(0, work.Height - h)), w, h);
        }
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !Capture) return;
        Capture = false;
        if (!moving) return;
        moving = false;
        var center = new Point(Left + Width / 2, Top + Height / 2);
        var target = displays().FirstOrDefault(d => new Rectangle(d.Bounds.X, d.Bounds.Y, d.Bounds.Width, d.Bounds.Height).Contains(center)) ?? display;
        var placement = new WidgetPlacement(target.Id, Math.Max(0, (int)Math.Round((Left - target.WorkArea.X) / target.Scale)),
            Math.Max(0, (int)Math.Round((Top - target.WorkArea.Y) / target.Scale)),
            Math.Max(1, (int)Math.Round(Width / target.Scale)), Math.Max(1, (int)Math.Round(Height / target.Scale)));
        dropped(placement);
        dragState(false);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Width < 2 || Height < 2) return;
        using var shape = GlassMaterial.Rounded(new RectangleF(0, 0, Width, Height), Math.Min(24 * (float)(display?.Scale ?? 1), Math.Min(Width, Height) / 2f));
        Region = new Region(shape);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            var previous = frost;
            frost = null;
            previous?.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { finish(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}

public sealed class DesktopEditSession : IDisposable
{
    private readonly DesktopEditSurface surface;
    public DesktopEditSession(DisplayInfo display, Func<IReadOnlyList<DisplayInfo>> displays, Action<bool> dragState,
        Action<WidgetPlacement> dropped, Action finish)
        => surface = new(display, displays, dragState, dropped, finish);

    public void Show(nint owner, ClockFace face, WidgetPlacement placement, DisplayInfo display)
    {
        surface.SetWidget(face, placement, display);
        if (!surface.Visible) surface.Show(new WindowOwner(owner));
    }

    public void Dispose() => surface.Dispose();
    private sealed record WindowOwner(nint Handle) : IWin32Window;
}

