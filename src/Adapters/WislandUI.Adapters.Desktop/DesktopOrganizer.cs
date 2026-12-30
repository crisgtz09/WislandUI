using System.Diagnostics;
using System.Drawing.Drawing2D;
using Windows.UI.ViewManagement;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

public sealed class DesktopOrganizer : Form
{
    private readonly IDesktopOrganization organization;
    private readonly FlowLayoutPanel list;
    private readonly TextBox search;
    private readonly DisplayInfo display;
    private readonly bool light;
    private readonly Bitmap? frost;
    private readonly ToolTip tips = new();
    private IReadOnlyList<DesktopItem> entries = [];
    private readonly List<Bitmap> icons = [];

    public DesktopOrganizer(DisplayInfo display, IDesktopOrganization organization, string? captureDirectory = null)
    {
        this.display = display; this.organization = organization;
        Text = "Escritorio";
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;
        light = new UISettings().GetColorValue(UIColorType.Background).G > 127;
        BackColor = light ? Color.FromArgb(244, 245, 248) : Color.FromArgb(26, 28, 34);
        ForeColor = light ? Color.FromArgb(25, 27, 33) : Color.WhiteSmoke;
        Font = new Font("Segoe UI", Px(13), GraphicsUnit.Pixel);
        var content = DesktopSurfaceLayout.ContentArea(display);
        int width = Math.Min(content.Width, Px(660)), height = Math.Min(content.Height, Px(430));
        Bounds = new Rectangle(content.X + (content.Width - width) / 2, content.Y + (content.Height - height) / 2, width, height);
        using var shape = GlassMaterial.Rounded(new RectangleF(0, 0, width, height), Math.Min(Px(24), Math.Min(width, height) / 2f));
        Region = new Region(shape);
        frost = WallpaperFrost.Load(display.Bounds, new PixelBounds(Left, Top, Width, Height));
        var title = new Label { Text = "Escritorio", Font = new Font("Segoe UI Semibold", Px(21), GraphicsUnit.Pixel),
            ForeColor = ForeColor, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft,
            Bounds = new Rectangle(Px(20), Px(10), Math.Max(1, width - Px(128)), Px(40)) };
        var close = new GlassButton { Text = "×", AccessibleName = "Cerrar escritorio", ForeColor = ForeColor,
            Bounds = new Rectangle(width - Px(48), Px(10), Px(34), Px(34)) };
        close.Click += (_, _) => Close();
        var refresh = new GlassButton { Text = "↻", AccessibleName = "Actualizar escritorio", ForeColor = ForeColor,
            Bounds = new Rectangle(width - Px(88), Px(10), Px(34), Px(34)) };
        refresh.Click += (_, _) => LoadItems();
        search = new TextBox { PlaceholderText = "Buscar aplicaciones, carpetas o archivos", AccessibleName = "Buscar en escritorio",
            Font = new Font("Segoe UI", Px(14), GraphicsUnit.Pixel), BorderStyle = BorderStyle.FixedSingle,
            ForeColor = ForeColor, BackColor = BackColor, Bounds = new Rectangle(Px(20), Px(57), Math.Max(1, width - Px(40)), Px(32)) };
        list = new FlowLayoutPanel
        {
            Bounds = new Rectangle(Px(14), Px(96), Math.Max(1, width - Px(28)), Math.Max(1, height - Px(108))),
            AutoScroll = true, WrapContents = true, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent, Padding = new Padding(Px(4))
        };
        search.TextChanged += (_, _) => RenderItems();
        Controls.Add(title); Controls.Add(close); Controls.Add(refresh); Controls.Add(search); Controls.Add(list);
        Shown += (_, _) =>
        {
            LoadItems();
            if (captureDirectory is not null)
            {
                Directory.CreateDirectory(captureDirectory);
                using var bitmap = new Bitmap(Width, Height);
                DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height));
                bitmap.Save(Path.Combine(captureDirectory, "desktop-organizer.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
        };
        KeyDown += (_, args) => { if (args.KeyCode == Keys.Escape) Close(); };
    }
    private int Px(double value) => Math.Max(1, (int)Math.Round(value * display.Scale));
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if (Width < 3 || Height < 3 || display is null) return;
        new GlassMaterial(light, frost is null ? (byte)235 : (byte)190).Paint(e.Graphics, new RectangleF(1, 1, Width - 2, Height - 2),
            Math.Min(Px(24), Math.Min(Width, Height) / 2f), frost);
    }
    private void LoadItems() { entries = organization.List(); RenderItems(); }
    private void RenderItems()
    {
        list.SuspendLayout();
        try
        {
            foreach (Control control in list.Controls.Cast<Control>().ToArray()) control.Dispose();
            list.Controls.Clear();
            foreach (var icon in icons) icon.Dispose();
            icons.Clear();
            int width = Math.Max(1, list.ClientSize.Width - Px(30));
            int columns = Math.Max(1, width / Px(280)), tileWidth = Math.Max(1, width / columns - Px(8));
            var filter = search.Text.Trim();
            var matches = entries.Where(item => filter.Length == 0 || item.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)).ToArray();
            foreach (var group in matches.GroupBy(item => item.Kind))
            {
                var section = new Label { Text = Label(group.Key), Font = new Font("Segoe UI Semibold", Px(13), GraphicsUnit.Pixel),
                    ForeColor = ForeColor, BackColor = Color.Transparent, Size = new Size(width, Px(28)), Margin = new Padding(Px(4), Px(8), 0, 0) };
                list.Controls.Add(section); list.SetFlowBreak(section, true);
                foreach (var item in group)
                {
                    string title = item.Kind == DesktopItemKind.Application && Path.GetExtension(item.Name).Equals(".lnk", StringComparison.OrdinalIgnoreCase)
                        ? Path.GetFileNameWithoutExtension(item.Name) : item.Name;
                    using var icon = DesktopChrome.ReadIcon(item.Path);
                    var image = new Bitmap(Px(38), Px(38));
                    using (var g = Graphics.FromImage(image)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(icon, 0, 0, image.Width, image.Height); }
                    icons.Add(image);
                    var tile = new GlassButton { Text = title, AccessibleName = title, Image = image, ForeColor = ForeColor,
                        Size = new Size(tileWidth, Px(58)), Margin = new Padding(Px(3)) };
                    tile.Click += (_, _) => OpenItem(item);
                    tips.SetToolTip(tile, item.Name);
                    list.Controls.Add(tile);
                }
                list.SetFlowBreak(list.Controls[list.Controls.Count - 1], true);
            }
            if (matches.Length == 0)
                list.Controls.Add(new Label { Text = filter.Length == 0 ? "No hay elementos en el escritorio." : "No se encontraron resultados.",
                    ForeColor = ForeColor, BackColor = Color.Transparent, Size = new Size(width, Px(42)) });
        }
        finally { list.ResumeLayout(); }
    }
    private void OpenItem(DesktopItem item)
    {
        try { Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this, "No se pudo abrir el elemento.", Text); }
        catch (InvalidOperationException) { MessageBox.Show(this, "El elemento no está disponible.", Text); }
    }
    private static string Label(DesktopItemKind kind) => kind switch
    {
        DesktopItemKind.Folder => "Carpetas", DesktopItemKind.Application => "Aplicaciones", DesktopItemKind.Document => "Documentos",
        DesktopItemKind.Media => "Multimedia", DesktopItemKind.Archive => "Archivos comprimidos", _ => "Otros"
    };
    protected override void Dispose(bool disposing)
    {
        if (disposing) { tips.Dispose(); frost?.Dispose(); foreach (var icon in icons) icon.Dispose(); icons.Clear(); }
        base.Dispose(disposing);
    }
}
