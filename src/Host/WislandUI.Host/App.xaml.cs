using System.Diagnostics;
using Microsoft.UI.Xaml;
using WislandUI.Adapters.Memory.Widgets;
using WislandUI.Adapters.Sqlite.Widgets;
using WislandUI.Adapters.Windows.Desktop;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Application.UseCases;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Host;

public partial class App : Microsoft.UI.Xaml.Application
{
    private ClockWidgetWindow? window;

    public App()
    {
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        IDesktopInfo desktop = new DesktopInfoService(
            new SystemClock(TimeProvider.System),
            new WindowsBatteryStatusReader(),
            new WindowsDisplayTopology());

        window = new ClockWidgetWindow(desktop);
        var widgetWindow = window;
        widgetWindow.Activate();

        try
        {
            var layout = await Task.Run(() => LoadLayoutAsync(desktop));
            if (!widgetWindow.IsClosed)
            {
                widgetWindow.ApplyPlacement(layout.Widget.Placement, layout.Displays);
            }
        }
        catch (Exception exception)
        {
            Debug.WriteLine(exception);
            if (!widgetWindow.IsClosed)
            {
                widgetWindow.ShowLayoutError();
            }
        }
    }

    private static async Task<StartupLayout> LoadLayoutAsync(IDesktopInfo desktop)
    {
        var displays = desktop.GetDisplays();
        var primary = displays.FirstOrDefault(display => display.IsPrimary) ?? displays.FirstOrDefault();
        if (primary is null)
        {
            throw new InvalidOperationException("No usable monitor was found.");
        }

        string directory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException("Local application data is unavailable.");
        }

        string databasePath = Path.Combine(directory, "WislandUI", "layout.sqlite3");
        var catalog = new InMemoryWidgetCatalog([new WidgetDefinition("clock", 220, 140)]);
        IWidgetLayout layout = new WidgetLayoutService(catalog, new SqliteWidgetLayoutStore(databasePath));

        var widgets = await layout.ListAsync();
        var widget = widgets.FirstOrDefault(instance => instance.DefinitionKey == "clock")
            ?? await layout.AddAsync("clock", new WidgetPlacement(primary.Id, 24, 40, 300, 172));

        return new StartupLayout(widget, displays);
    }

    private sealed record StartupLayout(WidgetInstance Widget, IReadOnlyList<DisplayInfo> Displays);
}
