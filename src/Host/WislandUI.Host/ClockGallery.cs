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
    public ClockGallery(WidgetInstance original, IReadOnlyList<DisplayInfo> displays,
        Func<WidgetInstance, ClockOption, WidgetPlacement, Task> save)
    {
        Title = "Galería de widgets";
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
        var options = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        var root = new Grid { Padding = new(16), ColumnSpacing = 16 };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128) });
        root.ColumnDefinitions.Add(new ColumnDefinition());
        Content = new Border { CornerRadius = new(34), Child = root };
        var sidebar = new StackPanel { Spacing = 8 };
        sidebar.Children.Add(new TextBlock { Text = "Widgets", FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.Bold });
        var categories = new ListView { SelectionMode = ListViewSelectionMode.Single };
        categories.Items.Add("Todos");
        categories.Items.Add("Reloj");
        categories.SelectedIndex = 0;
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
        shelf.Children.Add(new ScrollViewer { Content = options, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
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
            button.Click += (_, _) => Select(option);
            options.Children.Add(button);
        }
        apply.Click += async (_, _) =>
        {
            apply.IsEnabled = false;
            try
            {
                await save(original, choice, placement);
                Close();
            }
            catch (Exception ex) { error.Text = ex.Message; apply.IsEnabled = true; }
        };
        root.Loaded += async (_, _) =>
        {
            try
            {
                ShowWidget();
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
            }
            catch (Exception ex) { error.Text = ex.Message; }
        };
    }

    private void Select(ClockOption option)
    {
        choice = option;
        placement = new WidgetPlacement(display.Id, placement.X, placement.Y, (int)Math.Round(option.Width * scale),
            (int)Math.Round(option.Height * scale));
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
    }
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, uint attribute, ref uint value, int size);
}
