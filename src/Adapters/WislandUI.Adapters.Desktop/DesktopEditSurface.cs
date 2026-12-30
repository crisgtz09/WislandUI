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

    public DesktopEditSurface(DisplayInfo display, Func<IReadOnlyList<DisplayInfo>> displays,
        Action<bool> dragState, Action<WidgetPlacement> dropped, Action finish)
    {
        this.display = display;
        this.displays = displays;
        this.dragState = dragState;
        this.dropped = dropped;
        this.finish = finish;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = Color.Magenta;
        TransparencyKey = BackColor;
        Cursor = Cursors.SizeAll;
        KeyPreview = true;
    }

    public void SetWidget(ClockFace selected, WidgetPlacement placement, DisplayInfo monitor)
    {
        face = selected;
        display = monitor;
        aspect = placement.Height / (double)placement.Width;
        var area = WidgetViewport.Resolve(placement, [monitor]);
        Bounds = new Rectangle(area.X, area.Y, area.Width, area.Height);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 1 || Height < 1) return;
        using var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height);
        ClockArtwork.Draw(bitmap, face, DateTimeOffset.Now, theme.GetColorValue(global::Windows.UI.ViewManagement.UIColorType.Background).G > 127, null, null);
        e.Graphics.DrawImageUnscaled(bitmap, 0, 0);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int grip = Grip;
        e.Graphics.FillEllipse(Brushes.WhiteSmoke, Width - grip, Height - grip, grip, grip);
        TextRenderer.DrawText(e.Graphics, "↘", Font, new Rectangle(Width - grip, Height - grip, grip, grip),
            Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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
            Size = new Size((int)Math.Round(dip * display.Scale), Math.Max(1, (int)Math.Round(dip * aspect * display.Scale)));
        }
        else
        {
            var work = monitor.WorkArea;
            int w = (int)Math.Round(start.Width * monitor.Scale / display.Scale);
            int h = (int)Math.Round(start.Height * monitor.Scale / display.Scale);
            int x = start.X + dx, y = start.Y + dy;
            int margin = (int)Math.Round(24 * monitor.Scale);
            int tolerance = (int)Math.Round(14 * monitor.Scale);
            int Snap(int value, params int[] points)
            {
                int nearest = points.MinBy(p => Math.Abs((long)value - p));
                return Math.Abs((long)nearest - value) <= tolerance ? nearest : value;
            }
            x = Snap(x, work.X + margin, work.X + work.Width - w - margin, work.X + (work.Width - w) / 2);
            y = Snap(y, work.Y + (int)Math.Round(50 * monitor.Scale));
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
