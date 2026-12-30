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
    public ControlCenterPanel(DisplayInfo display, IControlLayouts layouts, IDesktopInfo desktop, IAudioVolume audio, string? captureDirectory = null)
        => window = new(display, layouts, desktop, audio, captureDirectory);
    public bool Closed => window.IsDisposed;
    public void Open() { window.Show(); window.Activate(); }
    public void Dispose() => window.Dispose();

    private sealed class PanelWindow : Form
    {
        private readonly DisplayInfo display;
        private readonly IControlLayouts layouts;
        private readonly IDesktopInfo desktop;
        private readonly IAudioVolume audio;
        private readonly string? captureDirectory;
        private readonly bool light;
        private readonly Color tint;
        private readonly Color ink;
        private readonly System.Windows.Forms.Timer timer = new() { Interval = 5000 };
        private readonly Dictionary<ControlTile, Button> actions = [];
        private ControlLayout layout;
        private bool editing;
        private bool busy;
        private TrackBar? brightness;
        private Label? brightnessLabel;
        private TrackBar? volume;
        private Label? volumeLabel;
        private string? failure;
        private int revision;

        public PanelWindow(DisplayInfo display, IControlLayouts layouts, IDesktopInfo desktop, IAudioVolume audio, string? captureDirectory)
        {
            this.display = display;
            this.layouts = layouts;
            this.desktop = desktop;
            this.audio = audio;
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

        private int Px(double dip) => Math.Max(1, (int)Math.Round(dip * display.Scale));

        private void Rebuild()
        {
            revision++;
            SuspendLayout();
            try
            {
                while (Controls.Count != 0) Controls[0].Dispose();
                actions.Clear();
                brightness = null;
                brightnessLabel = null;
                volume = null;
                volumeLabel = null;
                var title = Card(12, 12, 328, 36, 18);
                AddButton(title, editing ? "Listo" : "Editar", 202, 0, 75, 36, async () =>
                {
                    editing = !editing;
                    failure = null;
                    Rebuild();
                    await RefreshState();
                });
                AddButton(title, "×", 280, 0, 44, 36, () => { Close(); return Task.CompletedTask; }, "Cerrar");
                AddLabel(title, "Centro de control", 12, 0, 183, 36);
                int column = 0, row = 0;
                foreach (var tile in layout.Tiles)
                {
                    bool wide = editing || tile is ControlTile.Brightness or ControlTile.Volume;
                    if (wide && column != 0) { column = 0; row++; }
                    int w = wide ? 328 : 159;
                    var card = Card(12 + column * 169, 58 + row * 85, w, 75, 20);
                    if (editing)
                    {
                        AddLabel(card, NameOf(tile), 12, 5, 128, 65);
                        AddButton(card, "↑", 140, 14, 48, 44, () => Change(layout.Move(tile, -1)), $"Subir {NameOf(tile)}");
                        AddButton(card, "↓", 191, 14, 48, 44, () => Change(layout.Move(tile, 1)), $"Bajar {NameOf(tile)}");
                        AddButton(card, "−", 260, 14, 48, 44, () => Change(layout.SetVisible(tile, false)), $"Quitar {NameOf(tile)}");
                    }
                    else if (tile == ControlTile.Brightness)
                    {
                        brightnessLabel = AddLabel(card, "Brillo", 14, 0, 300, 31);
                        brightness = new TrackBar { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None,
                            Enabled = false, AccessibleName = "Brillo", BackColor = tint };
                        Place(card, brightness, 10, 31, 304, 38);
                        brightness.MouseUp += async (_, _) => await WriteBrightness();
                        brightness.KeyUp += async (_, e) =>
                        {
                            if (e.KeyCode is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown)
                                await WriteBrightness();
                        };
                    }
                    else if (tile == ControlTile.Volume)
                    {
                        volumeLabel = AddLabel(card, "Sonido", 14, 0, 300, 31);
                        volume = new TrackBar { Minimum = 0, Maximum = 100, TickStyle = TickStyle.None,
                            Enabled = false, AccessibleName = "Sonido", BackColor = tint };
                        Place(card, volume, 10, 31, 304, 38);
                        volume.MouseUp += async (_, _) => await WriteVolume();
                        volume.KeyUp += async (_, e) =>
                        {
                            if (e.KeyCode is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown)
                                await WriteVolume();
                        };
                    }
                    else actions[tile] = AddButton(card, NameOf(tile), 2, 2, w - 4, 71,
                        () => ToggleRadio(tile), NameOf(tile));
                    column = wide ? 0 : (column + 1) % 2;
                    if (column == 0) row++;
                }
                if (column != 0) row++;
                if (editing)
                {
                    foreach (var tile in ControlLayout.Catalog.Except(layout.Tiles))
                    {
                        var add = Card(12, 58 + row * 85, 328, 75, 20);
                        AddButton(add, $"+  {NameOf(tile)}", 4, 4, 320, 67, () => Change(layout.SetVisible(tile, true)), $"Añadir {NameOf(tile)}");
                        row++;
                    }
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

        private async Task Change(ControlLayout changed)
        {
            try { layouts.Save(display.Id, changed); layout = changed; failure = null; }
            catch (Exception) { failure = "No se pudo guardar la distribución."; }
            Rebuild();
            await RefreshState();
        }

        private async Task RefreshState()
        {
            if (editing || busy || IsDisposed) return;
            int version = revision;
            busy = true;
            try
            {
                foreach (var (tile, button) in actions.ToArray())
                {
                    if (tile == ControlTile.Battery)
                    {
                        var value = desktop.GetBatteryStatus();
                        button.Text = "Batería\n" + (value.IsPresent == false ? "Sin batería" : value.Percentage is int pct ? $"{pct} %" : "No disponible");
                        continue;
                    }
                    var radio = await FindRadio(tile);
                    if (IsDisposed || version != revision) return;
                    button.Enabled = radio?.State is RadioState.On or RadioState.Off;
                    button.Text = NameOf(tile) + "\n" + (radio?.State switch
                    {
                        RadioState.On => "Activado", RadioState.Off => "Desactivado", _ => "No disponible"
                    });
                }
                if (brightness is not null && !brightness.Capture && !brightness.Focused)
                {
                    var value = await Task.Run(() => MonitorBrightness.Read(display));
                    if (IsDisposed || version != revision) return;
                    SetBrightness(value);
                }
                if (volume is not null && !volume.Capture && !volume.Focused)
                {
                    var value = await Task.Run(audio.Read);
                    if (IsDisposed || version != revision) return;
                    SetVolume(value);
                }
            }
            catch (Exception error) when (error is COMException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                if (version == revision && !IsDisposed)
                {
                    foreach (var (tile, button) in actions) { button.Text = NameOf(tile) + "\nNo disponible"; button.Enabled = false; }
                }
            }
            finally { busy = false; }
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

        private Button AddButton(Control parent, string text, int x, int y, int w, int h, Func<Task> click, string? name = null)
        {
            var button = new Button { Text = text, AccessibleName = name ?? text, ForeColor = ink,
                BackColor = Color.Transparent, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderSize = 0;
            button.Click += async (_, _) => await click();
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
            _ => throw new ArgumentOutOfRangeException(nameof(tile))
        };

        private void CapturePreview()
        {
            Directory.CreateDirectory(captureDirectory!);
            using var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height));
            bitmap.MakeTransparent(TransparencyKey);
            bitmap.Save(Path.Combine(captureDirectory!, "control-center.png"), ImageFormat.Png);
        }

        private sealed class GlassCard(bool light, int radius) : Panel
        {
            private Bitmap? frost;

            public void LoadFrost(PixelBounds screen, PixelBounds bounds)
            {
                frost?.Dispose();
                frost = WallpaperFrost.Load(screen, bounds);
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.Clear(BackColor);
                var material = new GlassMaterial(light, frost is null ? (byte)230 : (byte)116);
                material.Paint(e.Graphics, new RectangleF(1, 1, Width - 2, Height - 2), Math.Min(radius, Math.Min(Width, Height) / 2f - 1), frost);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) frost?.Dispose();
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
