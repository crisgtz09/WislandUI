using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WislandUI.Adapters.Desktop;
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
    private DesktopClockWidget? widget;
    private IDesktopInfo desktop = null!;
    private StartupLayout layout = null!;
    private int topologyTicks;
    private bool recovering;
    private ClockFace face;
    private DesktopTray? tray;
    private DispatcherQueueTimer? timer;
    private Mutex? instance;
    private bool ownsInstance;

    public App()
    {
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            instance = new Mutex(false, @"Local\WislandUI.DesktopPreview");
            try { ownsInstance = instance.WaitOne(0); }
            catch (AbandonedMutexException) { ownsInstance = true; }
            if (!ownsInstance)
            {
                Stop();
                return;
            }

            desktop = new DesktopInfoService(
                new SystemClock(TimeProvider.System),
                new WindowsBatteryStatusReader(),
                new WindowsDisplayTopology());

            layout = await Task.Run(() => LoadLayoutAsync(desktop));
            widget = new DesktopClockWidget(desktop, layout.Widget.Placement, layout.Displays);
            widget.Refresh();
            tray = new DesktopTray(Stop, selected =>
            {
                if (selected == face) return;
                face = selected;
                widget?.Dispose();
                widget = null;
            }, MoveClockAsync);
            tray.SetDisplays(layout.Displays, layout.Widget.Placement.MonitorId);
            timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick += OnTick;
            timer.Start();
            WriteLog("Desktop clock started.");
        }
        catch (Exception exception)
        {
            WriteLog(exception.ToString());
            DesktopTray.ShowStartupError("No se pudo iniciar el widget de escritorio. Consulta %LOCALAPPDATA%\\WislandUI\\startup.log.");
            Stop();
        }
    }

    private async Task MoveClockAsync(DisplayInfo destination)
    {
        try
        {
            var placement = layout.Widget.Placement;
            var source = WidgetViewport.Find(placement.MonitorId, layout.Displays)
                ?? layout.Displays.FirstOrDefault(d => d.IsPrimary) ?? layout.Displays.First();
            var target = WidgetViewport.Transfer(placement, source, destination);
            var current = layout;
            var moved = await Task.Run(async () => await current.Store.MoveAsync(current.Widget.Id, target));
            if (moved is null || tray is null) return;
            layout = layout with { Widget = moved };
            widget?.Dispose();
            widget = null;
        }
        catch (Exception exception)
        {
            WriteLog(exception.ToString());
            DesktopTray.ShowStartupError("No se pudo mover el reloj a la pantalla seleccionada.");
        }
    }

    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        try
        {
            if (widget is null || ++topologyTicks >= 5)
            {
                topologyTicks = 0;
                var displays = desktop.GetDisplays();
                if (widget is null || !layout.Displays.SequenceEqual(displays))
                {
                    widget?.Dispose();
                    widget = null;
                    layout = layout with { Displays = displays };
                    tray?.SetDisplays(displays, layout.Widget.Placement.MonitorId);
                    widget = new DesktopClockWidget(desktop, layout.Widget.Placement, displays, face);
                }
            }

            widget.Refresh();
            if (recovering) WriteLog("Desktop clock restored.");
            recovering = false;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            widget?.Dispose();
            widget = null;
            if (!recovering) WriteLog(exception.ToString());
            recovering = true;
        }
        catch (Exception exception)
        {
            WriteLog(exception.ToString());
            Stop();
        }
    }

    private void Stop()
    {
        timer?.Stop();
        if (timer is not null) timer.Tick -= OnTick;
        timer = null;
        tray?.Dispose();
        tray = null;
        widget?.Dispose();
        widget = null;
        if (ownsInstance) instance?.ReleaseMutex();
        ownsInstance = false;
        instance?.Dispose();
        instance = null;
        Exit();
    }

    private static async Task<StartupLayout> LoadLayoutAsync(IDesktopInfo desktop)
    {
        var displays = desktop.GetDisplays();
        var primary = displays.FirstOrDefault(display => display.IsPrimary) ?? displays.FirstOrDefault();
        if (primary is null)
        {
            throw new InvalidOperationException("No usable monitor was found.");
        }

        string directory = DataDirectory();
        var catalog = new InMemoryWidgetCatalog([new WidgetDefinition("clock", 220, 100)]);
        IWidgetLayout layout = new WidgetLayoutService(catalog, new SqliteWidgetLayoutStore(Path.Combine(directory, "layout.sqlite3")));

        var widgets = await layout.ListAsync();
        var widget = widgets.FirstOrDefault(instance => instance.DefinitionKey == "clock");
        if (widget is null)
        {
            widget = await layout.AddAsync("clock", DesktopClockWidget.DefaultPlacement(primary));
        }
        else if (widget.Placement is { X: 24, Y: 40, Width: 300, Height: 172 } or
                 { Y: 24, Width: 260, Height: 152 })
        {
            var display = WidgetViewport.Find(widget.Placement.MonitorId, displays);
            if (display is null) return new StartupLayout(widget, displays, layout);
            widget = await layout.MoveAsync(widget.Id, DesktopClockWidget.DefaultPlacement(display)) ?? widget;
        }
        else if (WidgetViewport.Find(widget.Placement.MonitorId, displays) is { } connected &&
                 connected.Id != widget.Placement.MonitorId)
        {
            var old = widget.Placement;
            var migrated = new WidgetPlacement(connected.Id, old.X, old.Y, old.Width, old.Height);
            widget = await layout.MoveAsync(widget.Id, migrated) ?? widget;
        }

        return new StartupLayout(widget, displays, layout);
    }

    private static string DataDirectory()
    {
        string directory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException("Local application data is unavailable.");
        }
        return Path.Combine(directory, "WislandUI");
    }

    private static void WriteLog(string message)
    {
        try
        {
            var directory = DataDirectory();
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "startup.log"), $"[{DateTimeOffset.Now:O}] {message}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private sealed record StartupLayout(WidgetInstance Widget, IReadOnlyList<DisplayInfo> Displays, IWidgetLayout Store);
}
