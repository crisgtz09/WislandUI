using System.Diagnostics;
using Windows.UI.ViewManagement;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

public sealed class DesktopOrganizer : Form
{
    private readonly IDesktopOrganization organization;
    private readonly ListView list;
    private readonly ImageList images;

    public DesktopOrganizer(DisplayInfo display, IDesktopOrganization organization)
    {
        this.organization = organization;
        Text = "Escritorio";
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        var work = display.WorkArea;
        int width = Math.Min(work.Width, (int)(640 * display.Scale));
        int height = Math.Min(Math.Max(1, work.Height - (int)(68 * display.Scale)), (int)(560 * display.Scale));
        Bounds = new Rectangle(work.X + (work.Width - width) / 2, work.Y + Math.Max(0, (work.Height - height) / 2), width, height);
        var light = new UISettings().GetColorValue(UIColorType.Background).G > 127;
        BackColor = light ? Color.FromArgb(244, 245, 248) : Color.FromArgb(26, 28, 34);
        ForeColor = light ? Color.FromArgb(25, 27, 33) : Color.White;
        Font = new Font("Segoe UI", 10);
        images = new ImageList
        {
            ColorDepth = ColorDepth.Depth32Bit,
            ImageSize = new Size(Math.Clamp((int)(32 * display.Scale), 16, 128), Math.Clamp((int)(32 * display.Scale), 16, 128))
        };
        list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Tile,
            TileSize = new Size(Math.Max(1, width / 2 - 24), Math.Max(36, images.ImageSize.Height + 12)),
            LargeImageList = images,
            FullRowSelect = true,
            MultiSelect = false,
            BackColor = BackColor,
            ForeColor = ForeColor,
            BorderStyle = BorderStyle.None,
            ShowGroups = true,
            ShowItemToolTips = true
        };
        var header = new Button
        {
            Text = "Actualizar escritorio",
            Dock = DockStyle.Top,
            Height = Math.Max(36, (int)(44 * display.Scale)),
            FlatStyle = FlatStyle.Flat,
            BackColor = BackColor,
            ForeColor = ForeColor
        };
        header.Click += (_, _) => LoadItems();
        list.ItemActivate += (_, _) => OpenItem();
        Controls.Add(list);
        Controls.Add(header);
        Shown += (_, _) => LoadItems();
    }

    private void LoadItems()
    {
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            list.Groups.Clear();
            images.Images.Clear();
            foreach (var group in organization.List().GroupBy(item => item.Kind))
            {
                var section = new ListViewGroup(Label(group.Key));
                list.Groups.Add(section);
                foreach (var item in group)
                {
                    using var icon = DesktopChrome.ReadIcon(item.Path);
                    images.Images.Add(icon);
                    list.Items.Add(new ListViewItem(item.Name, images.Images.Count - 1)
                    {
                        Group = section,
                        Tag = item,
                        ToolTipText = item.Path
                    });
                }
            }
        }
        finally { list.EndUpdate(); }
    }

    private void OpenItem()
    {
        if (list.SelectedItems.Count != 1 || list.SelectedItems[0].Tag is not DesktopItem item) return;
        try { Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this, "No se pudo abrir el elemento.", Text); }
        catch (InvalidOperationException) { MessageBox.Show(this, "El elemento no está disponible.", Text); }
    }

    private static string Label(DesktopItemKind kind) => kind switch
    {
        DesktopItemKind.Folder => "Carpetas",
        DesktopItemKind.Application => "Aplicaciones",
        DesktopItemKind.Document => "Documentos",
        DesktopItemKind.Media => "Multimedia",
        DesktopItemKind.Archive => "Archivos comprimidos",
        _ => "Otros"
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing) images.Dispose();
        base.Dispose(disposing);
    }
}
