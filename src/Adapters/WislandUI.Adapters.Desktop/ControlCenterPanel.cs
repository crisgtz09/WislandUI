using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Devices.Radios;
using Windows.UI.ViewManagement;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.ControlCenter;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

public sealed class ControlCenterPanel : IDisposable
{
    private readonly PanelWindow window;
    private bool openedExplicitly;
    public ControlCenterPanel(DisplayInfo display, IControlLayouts layouts, IDesktopInfo desktop, IAudioVolume audio, IMediaSessionControl media, string? captureDirectory = null)
        => window = new(display, layouts, desktop, audio, media, captureDirectory);
    public bool Closed => window.IsDisposed;
    public void Open()
    {
        openedExplicitly = true;
        window.OpenInteractive();
    }
    public void SetDesktopVisible(bool visible)
    {
        if (window.IsDisposed || openedExplicitly || window.Visible == visible) return;
        if (visible) window.Show(); else window.Hide();
    }
    public void Dispose() => window.Dispose();

    private sealed class PanelWindow : Form
    {
        private readonly DisplayInfo display;
        private readonly IControlLayouts layouts;
        private readonly IDesktopInfo desktop;
        private readonly IAudioVolume audio;
        private readonly IMediaSessionControl media;
        private readonly string? captureDirectory;
        private readonly bool light;
        private readonly Color tint;
        private readonly Color ink;
        private readonly System.Windows.Forms.Timer timer = new() { Interval = 5000 };
        private readonly Dictionary<ControlTile, Button> actions = [];
        private ControlLayout layout;
        private bool editing;
        private readonly Dictionary<ControlTile, Control> editCards = [];
        private Point dragStart;
        private ControlTile? dragTile;
        private bool busy;
        private GlassSlider? brightness;
        private Label? brightnessLabel;
        private GlassSlider? volume;
        private Label? volumeLabel;
        private Label? mediaTitle;
        private Label? mediaArtist;
        private Button? mediaPrevious;
        private Button? mediaToggle;
        private Button? mediaNext;
        private string? failure;
        private int revision;

        public PanelWindow(DisplayInfo display, IControlLayouts layouts, IDesktopInfo desktop, IAudioVolume audio, IMediaSessionControl media, string? captureDirectory)
        {
            this.display = display;
            this.layouts = layouts;
            this.desktop = desktop;
            this.audio = audio;
            this.media = media;
            this.captureDirectory = captureDirectory;
            layout = layouts.Load(display.Id);
            light = new UISettings().GetColorValue(UIColorType.Background).G > 127;
            tint = light ? Color.FromArgb(242, 243, 246) : Color.FromArgb(38, 39, 43);
            ink = light ? Color.FromArgb(25, 26, 29) : Color.WhiteSmoke;
            BackColor = Color.Magenta;
            TransparencyKey = BackColor;
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            KeyPreview = true;
            Text = "Centro de control";
            Font = new Font("Segoe UI", 10f, GraphicsUnit.Point);
            Shown += async (_, _) =>
            {
                Rebuild();
                await RefreshState();
                if (!IsDisposed && captureDirectory is not null) CapturePreview();
                if (!IsDisposed) timer.Start();
            };
            timer.Tick += async (_, _) => await RefreshState();
            KeyDown += (_, args) => { if (args.KeyCode == Keys.Escape) Close(); };
        }

        private bool interactive;
        protected override bool ShowWithoutActivation => !interactive;

        internal void OpenInteractive()
        {
            interactive = true;
            Show();
            Activate();
        }

        private int Px(double dip) => Math.Max(1, (int)Math.Round(dip * display.Scale));

        private void Rebuild()
        {
            revision++;
            SuspendLayout();
            try
            {
                while (Controls.Count != 0) Controls[0].Dispose();
                actions.Clear();
                editCards.Clear();
                brightness = null;
                brightnessLabel = null;
                volume = null;
                volumeLabel = null;
                mediaTitle = null;
                mediaArtist = null;
                mediaPrevious = null;
                mediaToggle = null;
                mediaNext = null;
                var title = Card(12, 12, 328, 36, 18);
                AddButton(title, editing ? "Listo" : "Editar", 202, 0, 75, 36, async () =>
                {
                    editing = !editing;
                    failure = null;
                    Rebuild();
                    await RefreshState();
                    if (editing && captureDirectory is not null) CapturePreview();
                }, editCommand: true);
                AddButton(title, "×", 280, 0, 44, 36, () => { Close(); return Task.CompletedTask; }, "Cerrar", true);
                AddLabel(title, "Centro de control", 12, 0, 183, 36);
                int column = 0, row = 0;
                foreach (var tile in layout.Tiles)
                {
                    bool wide = tile is ControlTile.Brightness or ControlTile.Volume or ControlTile.Media;
                    if (wide && column != 0) { column = 0; row++; }
                    int w = wide ? 328 : 159;
                    var card = Card(12 + column * 169, 58 + row * 85, w, 75, 20);
                    if (tile == ControlTile.Brightness)
                    {
                        brightnessLabel = AddLabel(card, "Brillo", 14, 0, editing ? 267 : 300, 31);
                        brightness = new GlassSlider { Enabled = false, AccessibleName = "Brillo", ForeColor = ink };
                        Place(card, brightness, 10, 31, 304, 38);
                        brightness.MouseUp += async (_, _) => { if (!editing) await WriteBrightness(); };
                        brightness.KeyUp += async (_, e) =>
                        {
                            if (!editing && e.KeyCode is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown)
                                await WriteBrightness();
                        };
                    }
                    else if (tile == ControlTile.Volume)
                    {
                        volumeLabel = AddLabel(card, "Sonido", 14, 0, editing ? 267 : 300, 31);
                        volume = new GlassSlider { Enabled = false, AccessibleName = "Sonido", ForeColor = ink };
                        Place(card, volume, 10, 31, 304, 38);
                        volume.MouseUp += async (_, _) => { if (!editing) await WriteVolume(); };
                        volume.KeyUp += async (_, e) =>
                        {
                            if (!editing && e.KeyCode is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown)
                                await WriteVolume();
                        };
                    }
                    else if (tile == ControlTile.Media)
                    {
                        mediaTitle = AddLabel(card, "Reproducción", 12, 3, 172, 34);
                        mediaTitle.AutoEllipsis = true;
                        mediaArtist = AddLabel(card, "Sin sesión activa", 12, 37, 172, 30);
                        mediaArtist.AutoEllipsis = true;
                        mediaPrevious = AddButton(card, "⏮", 185, editing ? 30 : 12, 42, editing ? 41 : 51, () => ControlMedia(MediaCommand.Previous), "Anterior");
                        mediaToggle = AddButton(card, "▶", 230, editing ? 30 : 12, 42, editing ? 41 : 51, () => ControlMedia(MediaCommand.TogglePlayback), "Reproducir o pausar");
                        mediaNext = AddButton(card, "⏭", 275, editing ? 30 : 12, 42, editing ? 41 : 51, () => ControlMedia(MediaCommand.Next), "Siguiente");
                        mediaPrevious.Enabled = mediaToggle.Enabled = mediaNext.Enabled = false;
                    }
                    else
                    {
                        var button = AddButton(card, NameOf(tile), 8, 2, w - (editing ? 42 : 16), 71,
                            () => tile is ControlTile.Settings or ControlTile.FileExplorer or ControlTile.TaskManager ? Launch(tile) : ToggleRadio(tile), NameOf(tile));
                        var icon = DrawTileIcon(tile);
                        button.Image = icon;
                        button.ImageAlign = ContentAlignment.MiddleLeft;
                        button.TextAlign = ContentAlignment.MiddleLeft;
                        button.TextImageRelation = TextImageRelation.ImageBeforeText;
                        button.Padding = new Padding(Px(2), 0, 0, 0);
                        button.Disposed += (_, _) => icon.Dispose();
                        actions[tile] = button;
                    }
                    if (editing)
                    {
                        editCards[tile] = card;
                        RegisterDrag(card, tile);
                        var remove = AddButton(card, "−", w - 33, 5, 26, 26,
                            () => Change(layout.SetVisible(tile, false)), $"Quitar {NameOf(tile)}", true);
                        ((GlassButton)remove).RemoveBadge = true;
                        remove.BringToFront();
                    }
                    column = wide ? 0 : (column + 1) % 2;
                    if (column == 0) row++;
                }
                if (column != 0) row++;
                if (editing)
                {
                    var available = ControlLayout.Catalog.Except(layout.Tiles).ToArray();
                    int addRows = Math.Max(1, (available.Length + 1) / 2);
                    var add = Card(12, 58 + row * 85, 328, 36 + addRows * 36, 18);
                    AddLabel(add, available.Length == 0 ? "Todos los controles están en uso" : "Añadir controles", 12, 0, 300, 32);
                    for (int i = 0; i < available.Length; i++)
                    {
                        var tile = available[i];
                        AddButton(add, $"+  {NameOf(tile)}", 8 + i % 2 * 156, 32 + i / 2 * 36, 148, 32,
                            () => Change(layout.SetVisible(tile, true)), $"Añadir {NameOf(tile)}", true);
                    }
                    row += (int)Math.Ceiling((48 + addRows * 36) / 85.0);
                }
                int height = 64 + row * 85;
                if (failure is not null)
                {
                    var card = Card(12, height, 328, 48, 16);
                    AddLabel(card, failure, 8, 0, 312, 48);
                    height += 52;
                }
                var work = display.WorkArea;
                int top = Math.Min(Px(56), Math.Max(0, work.Height - 1));
                AutoScroll = Px(height) > work.Height - top;
                ClientSize = new Size(Math.Min(Px(352), work.Width), Math.Min(Px(height), work.Height - top));
                Location = new Point(work.X + Math.Max(0, work.Width - Width - Px(12)), work.Y + top);
                foreach (var card in Controls.OfType<GlassCard>())
                    card.LoadFrost(display.Bounds, new PixelBounds(Left + card.Left, Top + card.Top, card.Width, card.Height));
            }
            finally { ResumeLayout(); }
        }

        private void RegisterDrag(Control control, ControlTile tile)
        {
            control.Cursor = Cursors.SizeAll;
            control.MouseDown += (_, args) =>
            {
                if (args.Button != MouseButtons.Left) return;
                dragTile = tile;
                dragStart = Cursor.Position;
                control.Capture = true;
            };
            control.MouseUp += (_, args) =>
            {
                if (args.Button != MouseButtons.Left || dragTile != tile) return;
                dragTile = null;
                var end = Cursor.Position;
                if (Math.Abs(end.X - dragStart.X) + Math.Abs(end.Y - dragStart.Y) < Px(8)) return;
                foreach (var (other, target) in editCards)
                {
                    if (other == tile || !target.RectangleToScreen(target.ClientRectangle).Contains(end)) continue;
                    var items = layout.Tiles.ToList();
                    int delta = items.IndexOf(other) - items.IndexOf(tile);
                    var next = layout;
                    int step = Math.Sign(delta);
                    for (int i = 0; i < Math.Abs(delta); i++) next = next.Move(tile, step);
                    BeginInvoke(new Action(async () => await Change(next)));
                    break;
                }
            };
            foreach (Control child in control.Controls) RegisterDrag(child, tile);
        }

        private async Task Change(ControlLayout changed)
        {
            try { layouts.Save(display.Id, changed); layout = changed; failure = null; }
            catch (Exception) { failure = "No se pudo guardar la distribución."; }
            Rebuild();
            await RefreshState();
        }

        private async Task RefreshState()
        {
            if (busy || IsDisposed) return;
            int version = revision;
            busy = true;
            try
            {
                foreach (var (tile, button) in actions.ToArray())
                {
                    if (tile is ControlTile.Settings or ControlTile.FileExplorer or ControlTile.TaskManager) continue;
                    if (tile == ControlTile.Battery)
                    {
                        var value = desktop.GetBatteryStatus();
                        button.Text = "Batería\n" + (value.IsPresent == false ? "Sin batería" : value.Percentage is int pct ? $"{pct} %" : "No disponible");
                        continue;
                    }
                    var radio = await FindRadio(tile);
                    if (IsDisposed || version != revision) return;
                    button.Enabled = editing || radio?.State is RadioState.On or RadioState.Off;
                    button.Text = NameOf(tile) + "\n" + (radio?.State switch
                    {
                        RadioState.On => "Activado", RadioState.Off => "Desactivado", _ => "No disponible"
                    });
                }
                if (brightness is not null && !brightness.Capture)
                {
                    var value = await Task.Run(() => MonitorBrightness.Read(display));
                    if (IsDisposed || version != revision) return;
                    SetBrightness(value);
                }
                if (volume is not null && !volume.Capture)
                {
                    var value = await Task.Run(audio.Read);
                    if (IsDisposed || version != revision) return;
                    SetVolume(value);
                }
                if (mediaTitle is not null)
                {
                    var state = await media.ReadAsync();
                    if (IsDisposed || version != revision) return;
                    SetMedia(state);
                }
            }
            catch (Exception error) when (error is COMException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                if (version == revision && !IsDisposed)
                {
                    foreach (var (tile, button) in actions)
                        if (tile is not (ControlTile.Settings or ControlTile.FileExplorer or ControlTile.TaskManager)) { button.Text = NameOf(tile) + "\nNo disponible"; button.Enabled = editing; }
                }
            }
            finally { busy = false; }
        }

        private void SetMedia(MediaSessionState? state)
        {
            if (mediaTitle is null || mediaArtist is null || mediaPrevious is null || mediaToggle is null || mediaNext is null) return;
            mediaTitle.Text = state?.Title ?? "Reproducción";
            mediaArtist.Text = state is null ? "Sin sesión activa" : string.IsNullOrWhiteSpace(state.Artist) ? "Sesión activa" : state.Artist;
            mediaPrevious.Enabled = state?.CanPrevious == true;
            mediaToggle.Enabled = state?.CanToggle == true;
            mediaToggle.Text = state?.Playing == true ? "Ⅱ" : "▶";
            mediaNext.Enabled = state?.CanNext == true;
        }

        private async Task ControlMedia(MediaCommand command)
        {
            if (editing) return;
            if (busy) return;
            busy = true;
            try { await media.ExecuteAsync(command); }
            finally { busy = false; }
            if (!IsDisposed) await RefreshState();
        }

        private Task Launch(ControlTile tile)
        {
            try
            {
                string target = tile switch
                {
                    ControlTile.Settings => "ms-settings:",
                    ControlTile.TaskManager => Path.Combine(Environment.SystemDirectory, "Taskmgr.exe"),
                    _ => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")
                };
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
                Close();
            }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                failure = "No se pudo abrir el acceso.";
                Rebuild();
            }
            return Task.CompletedTask;
        }

        private Bitmap DrawTileIcon(ControlTile tile)
        {
            var bitmap = new Bitmap(Px(30), Px(30), PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(bitmap.Width / 30f, bitmap.Height / 30f);
            using var circle = new SolidBrush(Color.FromArgb(52, ink));
            g.FillEllipse(circle, 0, 0, 30, 30);
            using var pen = new Pen(ink, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using var dot = new SolidBrush(ink);
            switch (tile)
            {
                case ControlTile.Wifi:
                    g.DrawArc(pen, 5, 7, 20, 20, 215, 110);
                    g.DrawArc(pen, 9, 12, 12, 12, 215, 110);
                    g.FillEllipse(dot, 13, 20, 4, 4);
                    break;
                case ControlTile.Bluetooth:
                    g.DrawLines(pen, new Point[] { new(10, 9), new(21, 20), new(15, 25), new(15, 5), new(21, 10), new(10, 21) });
                    break;
                case ControlTile.Battery:
                    g.DrawRectangle(pen, 6, 10, 17, 10);
                    g.DrawLine(pen, 25, 13, 25, 17);
                    g.FillRectangle(dot, 9, 13, 8, 4);
                    break;
                case ControlTile.Settings:
                    g.DrawLine(pen, 7, 10, 23, 10);
                    g.DrawLine(pen, 7, 20, 23, 20);
                    g.FillEllipse(dot, 10, 7, 6, 6);
                    g.FillEllipse(dot, 17, 17, 6, 6);
                    break;
                case ControlTile.TaskManager:
                    g.DrawLines(pen, new Point[] { new(5, 21), new(10, 15), new(14, 18), new(19, 8), new(25, 12) });
                    break;
                case ControlTile.FileExplorer:
                    g.DrawLines(pen, new Point[] { new(6, 21), new(6, 9), new(13, 9), new(16, 12), new(24, 12), new(24, 21), new(6, 21) });
                    break;
            }
            return bitmap;
        }

        private async Task ToggleRadio(ControlTile tile)
        {
            if (tile == ControlTile.Battery || busy) return;
            busy = true;
            try
            {
                var access = await Radio.RequestAccessAsync();
                var radio = access == RadioAccessStatus.Allowed ? await FindRadio(tile) : null;
                if (radio is null || radio.State is not (RadioState.On or RadioState.Off) ||
                    await radio.SetStateAsync(radio.State == RadioState.On ? RadioState.Off : RadioState.On) != RadioAccessStatus.Allowed)
                    throw new UnauthorizedAccessException();
                failure = null;
            }
            catch (Exception error) when (error is COMException or UnauthorizedAccessException)
            { failure = "Windows no permitió cambiar el estado de la radio."; }
            finally { busy = false; }
            if (!IsDisposed) { Rebuild(); await RefreshState(); }
        }

        private static async Task<Radio?> FindRadio(ControlTile tile)
        {
            var radios = await Radio.GetRadiosAsync();
            var kind = tile == ControlTile.Wifi ? RadioKind.WiFi : RadioKind.Bluetooth;
            return radios.FirstOrDefault(item => item.Kind == kind);
        }

        private async Task WriteBrightness()
        {
            if (brightness is not { Enabled: true } slider) return;
            int value = slider.Value;
            slider.Enabled = false;
            int version = revision;
            var result = await Task.Run(() => MonitorBrightness.Write(display, value));
            if (!IsDisposed && version == revision) SetBrightness(result);
        }

        private async Task WriteVolume()
        {
            if (volume is not { Enabled: true } slider) return;
            int value = slider.Value;
            slider.Enabled = false;
            int version = revision;
            var result = await Task.Run(() => audio.Write(value));
            if (!IsDisposed && version == revision) SetVolume(result);
        }

        private void SetVolume(int? value)
        {
            if (volume is null || volumeLabel is null) return;
            volume.Enabled = value.HasValue;
            volumeLabel.Text = value.HasValue ? $"Sonido   {value} %" : "Sonido · No disponible";
            if (value.HasValue) volume.Value = value.Value;
        }

        private void SetBrightness(int? value)
        {
            if (brightness is null || brightnessLabel is null) return;
            brightness.Enabled = value.HasValue;
            brightnessLabel.Text = value.HasValue ? $"Brillo   {value} %" : "Brillo · No disponible";
            if (value.HasValue) brightness.Value = value.Value;
        }

        private Panel Card(int x, int y, int width, int height, int radius)
        {
            var panel = new GlassCard(light, Px(radius)) { BackColor = tint, ForeColor = ink };
            Place(this, panel, x, y, width, height);
            using var path = GlassMaterial.Rounded(new RectangleF(0, 0, panel.Width, panel.Height), Px(radius));
            panel.Region = new Region(path);
            return panel;
        }

        private Button AddButton(Control parent, string text, int x, int y, int w, int h, Func<Task> click, string? name = null, bool editCommand = false)
        {
            var button = new GlassButton { Text = text, AccessibleName = name ?? text, ForeColor = ink };
            button.Click += async (_, _) => { if (!editing || editCommand) await click(); };
            Place(parent, button, x, y, w, h);
            return button;
        }

        private Label AddLabel(Control parent, string text, int x, int y, int w, int h)
        {
            var label = new Label { Text = text, ForeColor = ink, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft };
            Place(parent, label, x, y, w, h);
            return label;
        }

        private void Place(Control parent, Control child, int x, int y, int w, int h)
        {
            child.SetBounds(x == 0 ? 0 : Px(x), y == 0 ? 0 : Px(y), Px(w), Px(h));
            parent.Controls.Add(child);
        }

        private static string NameOf(ControlTile tile) => tile switch
        {
            ControlTile.Wifi => "Wi-Fi", ControlTile.Bluetooth => "Bluetooth",
            ControlTile.Brightness => "Brillo", ControlTile.Battery => "Batería", ControlTile.Volume => "Sonido",
            ControlTile.Settings => "Ajustes", ControlTile.FileExplorer => "Archivos", ControlTile.Media => "Reproducción", ControlTile.TaskManager => "Procesos",
            _ => throw new ArgumentOutOfRangeException(nameof(tile))
        };

        private void CapturePreview()
        {
            Directory.CreateDirectory(captureDirectory!);
            using var source = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            DrawToBitmap(source, new Rectangle(0, 0, Width, Height));
            using var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            using (var visible = new Region())
            {
                visible.MakeEmpty();
                foreach (var card in Controls.OfType<GlassCard>())
                {
                    using var shape = card.Region?.Clone();
                    if (shape is null) continue;
                    shape.Translate(card.Left, card.Top);
                    visible.Union(shape);
                }
                graphics.SetClip(visible, CombineMode.Replace);
                graphics.DrawImageUnscaled(source, 0, 0);
            }
            bitmap.Save(Path.Combine(captureDirectory!, editing ? "control-center-edit.png" : "control-center.png"), ImageFormat.Png);
        }

        private sealed class GlassCard : Panel
        {
            private readonly WallpaperBackdrop backdrop;
            private readonly bool light;
            private readonly int radius;

            internal GlassCard(bool light, int radius)
            {
                this.light = light;
                this.radius = radius;
                backdrop = new(WallpaperFrost.Load, Invalidate, "Control center card");
            }

            public void LoadFrost(PixelBounds screen, PixelBounds bounds)
            {
                _ = backdrop.RequestAsync(screen, bounds);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var background = new SolidBrush(BackColor);
                e.Graphics.FillRectangle(background, ClientRectangle);
                var frost = backdrop.Image;
                var material = new GlassMaterial(light, frost is null ? (byte)230 : (byte)116);
                material.Paint(e.Graphics, new RectangleF(1, 1, Width - 2, Height - 2), Math.Min(radius, Math.Min(Width, Height) / 2f - 1), frost);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) backdrop.Dispose();
                base.Dispose(disposing);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }
}


