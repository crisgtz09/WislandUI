using System.Drawing.Drawing2D;

namespace WislandUI.Adapters.Desktop;

internal sealed class GlassButton : Button
{
    private bool hovered;
    private bool pressed;
    internal bool RemoveBadge { get; set; }

    public GlassButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        FlatAppearance.BorderSize = 0;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if (Width < 3 || Height < 3) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new RectangleF(1, 1, Width - 2, Height - 2);
        if (RemoveBadge)
        {
            using var fill = new SolidBrush(hovered ? Color.FromArgb(223, 68, 78) : Color.FromArgb(196, 48, 61));
            g.FillEllipse(fill, bounds);
            using var line = new Pen(Color.White, Math.Max(1f, Width / 15f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(line, Width * .33f, Height * .5f, Width * .67f, Height * .5f);
            return;
        }
        float radius = Math.Min(14 * DeviceDpi / 96f, Math.Min(bounds.Width, bounds.Height) / 2f);
        using var path = GlassMaterial.Rounded(bounds, radius);
        if (Enabled && (hovered || pressed))
        {
            using var highlight = new SolidBrush(Color.FromArgb(pressed ? 42 : 22, ForeColor));
            g.FillPath(highlight, path);
        }
        if (Focused && ShowFocusCues)
        {
            using var outline = new Pen(Color.FromArgb(105, ForeColor), 1);
            g.DrawPath(outline, path);
        }
        var content = new Rectangle(Padding.Left + 4, Padding.Top + 2,
            Math.Max(1, Width - Padding.Horizontal - 8), Math.Max(1, Height - Padding.Vertical - 4));
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
        if (Image is { } icon)
        {
            int size = Math.Min(content.Height, Math.Min(icon.Width, content.Width / 2));
            g.DrawImage(icon, new Rectangle(content.X, content.Y + (content.Height - size) / 2, size, size));
            content.X += size + 6;
            content.Width = Math.Max(1, content.Width - size - 6);
            flags |= TextFormatFlags.Left;
        }
        else flags |= TextFormatFlags.HorizontalCenter;
        var color = Enabled ? ForeColor : Color.FromArgb((ForeColor.R + 128) / 2, (ForeColor.G + 128) / 2, (ForeColor.B + 128) / 2);
        TextRenderer.DrawText(g, Text, Font, content, color, flags);
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { pressed = false; Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
}

