using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;
using WislandUI.Adapters.Desktop;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Host;

internal sealed class ClockGallery : Window
{
    private readonly DesktopEditSession session;
    private DisplayInfo display;
    private WidgetPlacement placement;
    private readonly Button fold = new() { Content = "▾ Ocultar" };
    private bool folded;
    private double scale = 1;

    private readonly TextBlock error = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Dictionary<ClockFace, BitmapImage> previews = [];
    private ClockOption choice;
    internal bool EditingClock { get; private set; }
    private readonly Action beginClock;
    private bool busy;
    private readonly Dictionary<LiveWidgetKind, BitmapImage> livePreviews = [];
    private readonly List<(string Category, Button Card)> tiles = [];
    private readonly Grid cards = new() { ColumnSpacing = 10, RowSpacing = 8 };
    public ClockGallery(WidgetInstance original, IReadOnlyList<DisplayInfo> displays,
        Func<WidgetInstance, ClockOption, WidgetPlacement, Task> save, string[] active,
        Func<LiveWidgetOption, Task<bool>> toggle, Action beginClock, WislandUI.Application.Ports.Inbound.ISystemStatus status,
        Func<MediaSessionState?> media, string? captureDirectory = null)
    {
        Title = "Galería de widgets";
        this.beginClock = beginClock;
        placement = original.Placement;
        display = WidgetViewport.Find(placement.MonitorId, displays) ?? displays.FirstOrDefault(d => d.IsPrimary) ?? displays.First();
        choice = ClockOptions.For(ClockOptions.FromKey(original.DefinitionKey));
        var presenter = (Microsoft.UI.Windowing.OverlappedPresenter)AppWindow.Presenter;
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = false;
        AppWindow.IsShownInSwitchers = false;
        SystemBackdrop = new DesktopAcrylicBackdrop();
        var handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        uint border = 0xFFFFFFFE, corners = 2;
        DwmSetWindowAttribute(handle, 34, ref border, sizeof(uint));
        DwmSetWindowAttribute(handle, 33, ref corners, sizeof(uint));
        var shelf = new StackPanel { Spacing = 14 };
        for (int i = 0; i < 4; i++) cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        var root = new Grid { Padding = new(16), ColumnSpacing = 16 };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128) });
        root.ColumnDefinitions.Add(new ColumnDefinition());
        Content = new Border { CornerRadius = new(34), Child = root };
        var sidebar = new StackPanel { Spacing = 8 };
        sidebar.Children.Add(new TextBlock { Text = "Widgets", FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.Bold });
        var categories = new ListView { SelectionMode = ListViewSelectionMode.Single };
        categories.Items.Add("Todos");
        categories.Items.Add("Reloj");
        categories.Items.Add("Sistema");
        categories.Items.Add("Calendario");
        categories.Items.Add("Multimedia");
        categories.SelectedIndex = 0;
        categories.SelectionChanged += (_, _) => LayoutCards(categories.SelectedItem as string ?? "Todos");
        sidebar.Children.Add(categories);
        root.Children.Add(sidebar);
        Grid.SetColumn(shelf, 1);
        root.Children.Add(shelf);
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var (label, value) in new[] { ("Pequeño", .8), ("Mediano", 1d), ("Grande", 1.35) })
        {
            var size = new Button { Content = label, CornerRadius = new(15) };
            size.Click += (_, _) => { scale = value; Select(choice); };
            toolbar.Children.Add(size);
        }
        toolbar.Children.Add(fold);
        fold.Click += (_, _) => SetFolded(!folded);
        var apply = new Button { Content = "Listo", CornerRadius = new(17) };
        toolbar.Children.Add(apply);
        shelf.Children.Add(new ScrollViewer { Content = toolbar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
        shelf.Children.Add(new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 260 });
        shelf.Children.Add(error);
        session = new DesktopEditSession(display, () => displays, SetFolded, moved =>
        {
            display = WidgetViewport.Find(moved.MonitorId, displays) ?? display;
            placement = moved;
            ShowWidget();
        }, Close);
        Closed += (_, _) => session.Dispose();
        root.KeyDown += (_, args) => { if (args.Key == Windows.System.VirtualKey.Escape) Close(); };
        foreach (var option in ClockOptions.All)
        {
            var bitmap = new BitmapImage();
            previews.Add(option.Face, bitmap);
            var card = new StackPanel { Spacing = 4 };
            card.Children.Add(new Image { Source = bitmap, Width = 122, Height = 70 });
            card.Children.Add(new TextBlock { Text = option.Label, HorizontalAlignment = HorizontalAlignment.Center });
            var button = new Button { Content = card, CornerRadius = new(18), Padding = new(10) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, option.Label);
            button.Click += (_, _) => Select(option);
            tiles.Add(("Reloj", button));
        }
        foreach (var option in LiveWidgetOptions.All)
        {
            var bitmap = new BitmapImage();
            livePreviews.Add(option.Kind, bitmap);
            bool enabled = active.Contains(option.Definition.Key);
            var card = new StackPanel { Spacing = 3 };
            card.Children.Add(new Image { Source = bitmap, Width = 122, Height = 70 });
            card.Children.Add(new TextBlock { Text = option.Label, HorizontalAlignment = HorizontalAlignment.Center });
            var action = new TextBlock { Text = enabled ? "Quitar" : "Añadir", Opacity = .75, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center };
            card.Children.Add(action);
            var button = new Button { Content = card, CornerRadius = new(18), Padding = new(8) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, option.Label + " — " + action.Text);
            button.Click += async (_, _) =>
            {
                if (busy) return;
                busy = true;
                button.IsEnabled = false;
                try
                {
                    enabled = await toggle(option);
                    action.Text = enabled ? "Quitar" : "Añadir";
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, option.Label + " — " + action.Text);
                    error.Text = "";
                }
                catch (Exception ex) { error.Text = ex.Message; }
                finally { button.IsEnabled = true; busy = false; }
            };
            tiles.Add((option.Kind == LiveWidgetKind.Calendar ? "Calendario" : option.Kind == LiveWidgetKind.Media ? "Multimedia" : "Sistema", button));
        }
        LayoutCards("Todos");
        apply.Click += async (_, _) =>
        {
            apply.IsEnabled = false;
            try
            {
                if (busy) { apply.IsEnabled = true; return; }
                if (EditingClock) await save(original, choice, placement);
                Close();
            }
            catch (Exception ex) { error.Text = ex.Message; apply.IsEnabled = true; }
        };
        root.Loaded += async (_, _) =>
        {
            try
            {
                PositionGallery();
                root.Background = new SolidColorBrush(root.ActualTheme == ElementTheme.Light
                    ? Windows.UI.Color.FromArgb(208, 239, 241, 245) : Windows.UI.Color.FromArgb(208, 29, 32, 38));
                var now = DateTimeOffset.Now;
                foreach (var option in ClockOptions.All)
                {
                    using var stream = new InMemoryRandomAccessStream();
                    using var writer = new DataWriter(stream);
                    writer.WriteBytes(ClockArtwork.Preview(option.Face, now, root.ActualTheme == ElementTheme.Light));
                    await writer.StoreAsync();
                    writer.DetachStream();
                    stream.Seek(0);
                    await previews[option.Face].SetSourceAsync(stream);
                }
                SystemStatus data;
                try { data = status.Read(); } catch (System.ComponentModel.Win32Exception) { data = new(null, null); }
                foreach (var option in LiveWidgetOptions.All)
                {
                    using var stream = new InMemoryRandomAccessStream();
                    using var writer = new DataWriter(stream);
                    writer.WriteBytes(LiveDesktopWidget.Preview(option.Kind, data, media(), now, root.ActualTheme == ElementTheme.Light));
                    await writer.StoreAsync();
                    writer.DetachStream();
                    stream.Seek(0);
                    await livePreviews[option.Kind].SetSourceAsync(stream);
                }
                if (captureDirectory is not null) await CaptureVisualAsync(root, captureDirectory);
            }
            catch (Exception ex) { error.Text = ex.Message; }
        };
    }

    private static async Task CaptureVisualAsync(FrameworkElement root, string directory)
    {
        var target = new RenderTargetBitmap();
        await target.RenderAsync(root);
        var pixels = await target.GetPixelsAsync();
        using var reader = DataReader.FromBuffer(pixels);
        var bytes = new byte[pixels.Length];
        reader.ReadBytes(bytes);
        Directory.CreateDirectory(directory);
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
            (uint)target.PixelWidth, (uint)target.PixelHeight, 96, 96, bytes);
        await encoder.FlushAsync();
        stream.Seek(0);
        using var output = new DataReader(stream);
        await output.LoadAsync((uint)stream.Size);
        var png = new byte[stream.Size];
        output.ReadBytes(png);
        await File.WriteAllBytesAsync(Path.Combine(directory, "widget-gallery.png"), png);
    }

    private void LayoutCards(string category)
    {
        cards.Children.Clear();
        cards.RowDefinitions.Clear();
        int i = 0;
        foreach (var tile in tiles.Where(t => category == "Todos" || t.Category == category))
        {
            int row = i / 4;
            if (cards.RowDefinitions.Count <= row) cards.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(tile.Card, row);
            Grid.SetColumn(tile.Card, i % 4);
            cards.Children.Add(tile.Card);
            i++;
        }
    }

    private void Select(ClockOption option)
    {
        if (!EditingClock) { EditingClock = true; beginClock(); }
        choice = option;
        double factor = Math.Max(scale, Math.Max(option.Definition.MinimumWidth / (double)option.Width, option.Definition.MinimumHeight / (double)option.Height));
        placement = new WidgetPlacement(display.Id, placement.X, placement.Y, (int)Math.Ceiling(option.Width * factor),
            (int)Math.Ceiling(option.Height * factor));
        ShowWidget();
    }

    private void ShowWidget()
    {
        PositionGallery();
        session.Show(WinRT.Interop.WindowNative.GetWindowHandle(this), choice.Face, placement, display);
    }

    private void SetFolded(bool value)
    {
        folded = value;
        fold.Content = folded ? "▴ Mostrar" : "▾ Ocultar";
        PositionGallery();
    }

    private void PositionGallery()
    {
        var bounds = DesktopSurfaceLayout.Gallery(display, folded);
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(bounds.X, bounds.Y, bounds.Width, bounds.Height));
        int radius = (int)Math.Round(25 * display.Scale);
        var region = CreateRoundRectRgn(0, 0, bounds.Width + 1, bounds.Height + 1, radius * 2, radius * 2);
        if (region != 0 && SetWindowRgn(WinRT.Interop.WindowNative.GetWindowHandle(this), region, true) == 0) DeleteObject(region);
    }
    [DllImport("gdi32.dll")] private static extern nint CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint obj);
    [DllImport("user32.dll")] private static extern int SetWindowRgn(nint window, nint region, bool redraw);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, uint attribute, ref uint value, int size);
}

