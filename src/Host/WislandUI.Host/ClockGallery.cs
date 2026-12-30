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
    private readonly Canvas board = new() { Height = 220 };
    private readonly Border screen = new() { CornerRadius = new(6), Background = Brush(46, 52, 63) };
    private readonly Image image = new();
    private readonly Thumb handle = new() { Opacity = 0 };
    private readonly NumberBox x = Field("X");
    private readonly NumberBox y = Field("Y");
    private readonly NumberBox width = Field("Ancho");
    private readonly ComboBox monitors = new() { Header = "Pantalla" };
    private readonly TextBlock error = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Dictionary<ClockFace, BitmapImage> previews = [];
    private ClockOption choice;
    private DisplayInfo Display => (DisplayInfo)((ComboBoxItem)monitors.SelectedItem).Tag;
    private double factor;
    private double left;
    private double top;
    private bool ready;
    private double heightRatio;

    public ClockGallery(WidgetInstance original, IReadOnlyList<DisplayInfo> displays,
        Func<WidgetInstance, ClockOption, WidgetPlacement, Task> save)
    {
        Title = "Galería de widgets";
        AppWindow.Resize(new Windows.Graphics.SizeInt32(690, 690));
        choice = ClockOptions.For(ClockOptions.FromKey(original.DefinitionKey));
        var options = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var root = new StackPanel { Padding = new(20), Spacing = 12 };
        Content = new ScrollViewer { Content = root };
        foreach (var option in ClockOptions.All)
        {
            var bitmap = new BitmapImage();
            previews.Add(option.Face, bitmap);
            var card = new StackPanel { Spacing = 4 };
            card.Children.Add(new Image { Source = bitmap, Width = 145, Height = 75 });
            card.Children.Add(new TextBlock { Text = option.Label, HorizontalAlignment = HorizontalAlignment.Center });
            var button = new Button { Content = card };
            button.Click += (_, _) =>
            {
                choice = option;
                heightRatio = option.Height / (double)option.Width;
                width.Minimum = option.Definition.MinimumWidth;
                width.Value = option.Width;
                Draw();
            };
            options.Children.Add(button);
        }
        root.Children.Add(options);
        foreach (var display in displays)
            monitors.Items.Add(new ComboBoxItem { Content = $"{display.DeviceName} · {display.Bounds.Width} × {display.Bounds.Height}", Tag = display });
        var initial = WidgetViewport.Find(original.Placement.MonitorId, displays) ?? displays.FirstOrDefault(d => d.IsPrimary) ?? displays.First();
        monitors.SelectedIndex = displays.ToList().IndexOf(initial);
        root.Children.Add(monitors);
        board.Children.Add(screen);
        board.Children.Add(image);
        board.Children.Add(handle);
        root.Children.Add(board);
        var fields = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var field in new[] { x, y, width }) fields.Children.Add(field);
        root.Children.Add(fields);
        root.Children.Add(error);
        var apply = new Button { Content = "Guardar" };
        root.Children.Add(apply);
        width.Minimum = choice.Definition.MinimumWidth;
        width.Value = original.Placement.Width;
        heightRatio = original.Placement.Height / (double)original.Placement.Width;
        x.Value = original.Placement.X;
        y.Value = original.Placement.Y;
        ready = true;
        monitors.SelectionChanged += (_, _) => Draw();
        foreach (var field in new[] { x, y, width }) field.ValueChanged += (_, _) => Draw();
        board.SizeChanged += (_, _) => Draw();
        handle.DragStarted += (_, _) => { left = x.Value; top = y.Value; };
        handle.DragDelta += (_, args) =>
        {
            if (factor <= 0) return;
            left += args.HorizontalChange / factor;
            top += args.VerticalChange / factor;
            x.Value = Snap(left, Display.WorkArea.Width / Display.Scale - WidthDip());
            y.Value = Snap(top, Display.WorkArea.Height / Display.Scale - HeightDip());
        };
        apply.Click += async (_, _) =>
        {
            apply.IsEnabled = false;
            try
            {
                if (!double.IsFinite(x.Value) || !double.IsFinite(y.Value) || !double.IsFinite(width.Value))
                    throw new InvalidOperationException("Introduce valores numéricos para la posición y el ancho.");
                await save(original, choice, new WidgetPlacement(Display.Id, (int)x.Value, (int)y.Value, WidthDip(), HeightDip()));
                Close();
            }
            catch (Exception ex) { error.Text = ex.Message; apply.IsEnabled = true; }
        };
        root.Loaded += async (_, _) =>
        {
            try
            {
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

    private void Draw()
    {
        if (!ready || board.ActualWidth <= 0 || !double.IsFinite(width.Value) ||
            !double.IsFinite(x.Value) || !double.IsFinite(y.Value)) return;
        var area = Display.WorkArea;
        factor = Math.Min(board.ActualWidth * Display.Scale / area.Width, board.Height * Display.Scale / area.Height);
        screen.Width = area.Width * factor / Display.Scale;
        screen.Height = area.Height * factor / Display.Scale;
        var origin = (board.ActualWidth - screen.Width) / 2;
        Canvas.SetLeft(screen, origin);
        var resolved = WidgetViewport.Resolve(new WidgetPlacement(Display.Id, (int)x.Value, (int)y.Value, WidthDip(), HeightDip()), [Display]);
        image.Source = previews[choice.Face];
        foreach (FrameworkElement element in new FrameworkElement[] { image, handle })
        {
            element.Width = resolved.Width * factor / Display.Scale;
            element.Height = resolved.Height * factor / Display.Scale;
            Canvas.SetLeft(element, origin + (resolved.X - area.X) * factor / Display.Scale);
            Canvas.SetTop(element, (resolved.Y - area.Y) * factor / Display.Scale);
        }
    }

    private int WidthDip() => Math.Max(choice.Definition.MinimumWidth, (int)Math.Round(width.Value));
    private int HeightDip() => Math.Max(choice.Definition.MinimumHeight, (int)Math.Min(int.MaxValue, Math.Round(WidthDip() * heightRatio)));
    private static double Snap(double value, double limit)
        => limit <= 0 || value <= 8 ? 0 : Math.Round(value >= limit - 8 ? limit : value);
    private static NumberBox Field(string header) => new() { Header = header, Minimum = 0, Maximum = int.MaxValue, Width = 120,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
    private static SolidColorBrush Brush(byte red, byte green, byte blue) => new(Windows.UI.Color.FromArgb(255, red, green, blue));
}
