using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace WislandUI.Adapters.Desktop;

internal sealed class GlassSlider : Control
{
    private int value;

    public GlassSlider()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        TabStop = true;
        AccessibleRole = AccessibleRole.Slider;
    }

    [DefaultValue(0)]
    public int Value
    {
        get => value;
        set
        {
            int next = Math.Clamp(value, 0, 100);
            if (this.value == next) return;
            this.value = next;
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float inset = Math.Max(6, Height * .24f);
        float size = Math.Max(2, Height * .2f);
        float width = Math.Max(1, Width - 2 * inset);
        float center = Height / 2f;
        float filled = width * Value / 100f;
        var ink = ForeColor;
        using var track = new SolidBrush(Color.FromArgb(Enabled ? 65 : 35, ink));
        using var path = GlassMaterial.Rounded(new RectangleF(inset, center - size / 2f, width, size), Math.Min(size / 2f, width / 2f));
        g.FillPath(track, path);
        if (Enabled && filled > 0)
        {
            using var accent = new SolidBrush(Color.FromArgb(220, ink));
            using var fill = GlassMaterial.Rounded(new RectangleF(inset, center - size / 2f, filled, size), Math.Min(size / 2f, filled / 2f));
            g.FillPath(accent, fill);
        }
        float thumb = Math.Max(6, Height * .46f);
        using var knob = new SolidBrush(Color.FromArgb(Enabled ? 245 : 100, ink));
        g.FillEllipse(knob, inset + filled - thumb / 2, center - thumb / 2, thumb, thumb);
        if (Focused && ShowFocusCues)
        {
            using var outline = new Pen(ink, 1) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(outline, 1, 1, Width - 3, Height - 3);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (Enabled && e.Button == MouseButtons.Left)
        {
            Focus();
            Capture = true;
            MoveTo(e.X);
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Capture && Enabled) MoveTo(e.X);
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (Capture && e.Button == MouseButtons.Left)
        {
            MoveTo(e.X);
            Capture = false;
        }
        base.OnMouseUp(e);
    }

    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is
        Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown
        || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Enabled)
        {
            Value = e.KeyCode switch
            {
                Keys.Left or Keys.Down => Value - 1,
                Keys.Right or Keys.Up => Value + 1,
                Keys.PageDown => Value - 10,
                Keys.PageUp => Value + 10,
                Keys.Home => 0,
                Keys.End => 100,
                _ => Value
            };
        }
        base.OnKeyDown(e);
    }

    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    private void MoveTo(int x)
    {
        float inset = Math.Max(6, Height * .24f);
        Value = (int)Math.Round(100 * (x - inset) / Math.Max(1, Width - 2 * inset));
    }
}
