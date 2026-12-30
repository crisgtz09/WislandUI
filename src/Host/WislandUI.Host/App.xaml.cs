using Microsoft.UI.Dispatching;
using WislandUI.Adapters.Sqlite.ControlCenter;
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
    private DesktopOrganizer? organizer;
    private readonly List<DesktopChrome> chrome = [];
    private IDesktopInfo desktop = null!;
    private StartupLayout layout = null!;
    private readonly Dictionary<string, ControlCenterPanel> panels = [];
    private SqliteControlLayouts? controlLayouts;
    private int topologyTicks;
    private bool recovering;
    private ClockFace Face => ClockOptions.FromKey(layout.Widget.DefinitionKey);
    private Window? lifetimeWindow;
    private ClockGallery? gallery;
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

            lifetimeWindow = new Window();
            desktop = new DesktopInfoService(
                new SystemClock(TimeProvider.System),
                new WindowsBatteryStatusReader(),
                new WindowsDisplayTopology());

            layout = await Task.Run(() => LoadLayoutAsync(desktop));
            widget = new DesktopClockWidget(desktop, layout.Widget.Placement, layout.Displays, Face);
            widget.Refresh();
            tray = new DesktopTray(Stop, OpenGallery, SelectFaceAsync, MoveClockAsync);
            tray.SetFace(Face);
            tray.SetDisplays(layout.Displays, layout.Widget.Placement.MonitorId);
            tray.EnableControlCenter(OpenControlCenter);
            tray.EnableOrganization(OpenOrganizer);
            RebuildChrome(layout.Displays);
            if (Environment.GetCommandLineArgs().Contains("--chrome-visual-check", StringComparer.OrdinalIgnoreCase))
                chrome.First().Capture(Path.Combine(DataDirectory(), "chrome-visual-check"));
            timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick += OnTick;
            timer.Start();
            WriteLog("Desktop clock started.");
            if (Environment.GetCommandLineArgs().Contains("--control-center", StringComparer.OrdinalIgnoreCase))
                OpenControlCenter(layout.Displays[0].WorkArea.X, layout.Displays[0].WorkArea.Y);
            if (Environment.GetCommandLineArgs().Contains("--gallery", StringComparer.OrdinalIgnoreCase)) OpenGallery();
        }
        catch (Exception exception)
        {
            WriteLog(exception.ToString());
            DesktopTray.ShowStartupError("No se pudo iniciar el widget de escritorio. Consulta %LOCALAPPDATA%\\WislandUI\\startup.log.");
            Stop();
        }
    }

    private void RebuildChrome(IReadOnlyList<DisplayInfo> displays)
    {
        CloseChrome();
        foreach (var display in displays.OrderByDescending(item => item.IsPrimary))
            chrome.Add(new DesktopChrome(display, desktop, OpenControlCenter, OpenGallery, OpenOrganizer));
        foreach (var surface in chrome) surface.Refresh();
    }

    private void CloseChrome()
    {
        foreach (var surface in chrome) surface.Dispose();
        chrome.Clear();
    }

    private void OpenOrganizer(int x, int y)
    {
        var display = layout.Displays.FirstOrDefault(d => x >= d.Bounds.X && y >= d.Bounds.Y &&
            x < (long)d.Bounds.X + d.Bounds.Width && y < (long)d.Bounds.Y + d.Bounds.Height) ?? layout.Displays.First();
        organizer?.Dispose();
        organizer = new DesktopOrganizer(display, new DesktopOrganizationService(new WindowsDesktopItemReader()));
        organizer.Show();
        organizer.Activate();
    }

    private void OpenControlCenter(int x, int y)
    {
        try
        {
            var displays = desktop.GetDisplays();
            var display = displays.FirstOrDefault(d => x >= d.Bounds.X && y >= d.Bounds.Y &&
                x < (long)d.Bounds.X + d.Bounds.Width && y < (long)d.Bounds.Y + d.Bounds.Height)
                ?? displays.First();
            if (!panels.TryGetValue(display.Id, out var panel) || panel.Closed)
            {
                controlLayouts ??= new SqliteControlLayouts(Path.Combine(DataDirectory(), "layout.sqlite3"));
                panels[display.Id] = panel = new ControlCenterPanel(display, controlLayouts, desktop);
            }
            panel.Open();
        }
        catch (Exception exception)
        {
            WriteLog(exception.ToString());
            DesktopTray.ShowStartupError("No se pudo abrir el centro de control.");
        }
    }

    private void ClosePanels()
    {
        foreach (var panel in panels.Values) panel.Dispose();
        panels.Clear();
    }

    private void OpenGallery()
    {
        if (gallery is null)
        {
            gallery = new ClockGallery(layout.Widget, layout.Displays, SaveEditAsync);
            widget?.Dispose();
            widget = null;
            gallery.Closed += (_, _) => gallery = null;
        }
        gallery.Activate();
    }

    private async Task SelectFaceAsync(ClockFace selected)
    {
        if (Face == selected) return;
        var current = layout.Widget;
        var previous = current.Placement;
        var option = ClockOptions.For(selected);
        var placement = new WidgetPlacement(previous.MonitorId,
            Math.Max(0, previous.X + previous.Width - option.Width), previous.Y, option.Width, option.Height);
        try { await SaveEditAsync(current, option, placement); }
        catch (Exception exception) { WriteLog(exception.ToString()); DesktopTray.ShowStartupError(exception.Message); }
    }

    private async Task SaveEditAsync(WidgetInstance expected, ClockOption option, WidgetPlacement placement)
    {
        if (WidgetViewport.Find(placement.MonitorId, desktop.GetDisplays()) is null)
            throw new InvalidOperationException("La pantalla seleccionada se desconectó.");
        var store = layout.Store;
        var updated = await Task.Run(async () => await store.EditAsync(expected, option.Definition.Key, placement));
        if (updated is null) throw new InvalidOperationException("El reloj cambió. Vuelve a abrir la galería.");
        layout = layout with { Widget = updated };
        tray?.SetFace(Face);
        widget?.Dispose();
        widget = null;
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
            foreach (var surface in chrome) surface.Refresh();
            if (gallery is not null) return;
            if (widget is null || ++topologyTicks >= 5)
            {
                topologyTicks = 0;
                var displays = desktop.GetDisplays();
                if (widget is null || !layout.Displays.SequenceEqual(displays))
                {
                    widget?.Dispose();
                    widget = null;
                    if (!layout.Displays.SequenceEqual(displays))
                    {
                        ClosePanels();
                        organizer?.Dispose();
                        organizer = null;
                        RebuildChrome(displays);
                    }
                    layout = layout with { Displays = displays };
                    tray?.SetDisplays(displays, layout.Widget.Placement.MonitorId);
                    widget = new DesktopClockWidget(desktop, layout.Widget.Placement, displays, Face);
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
        CloseChrome();
        organizer?.Dispose();
        organizer = null;
        ClosePanels();
        timer?.Stop();
        if (timer is not null) timer.Tick -= OnTick;
        timer = null;
        gallery?.Close();
        tray?.Dispose();
        tray = null;
        widget?.Dispose();
        widget = null;
        if (ownsInstance) instance?.ReleaseMutex();
        ownsInstance = false;
        instance?.Dispose();
        instance = null;
        lifetimeWindow?.Close();
        lifetimeWindow = null;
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
        var catalog = new InMemoryWidgetCatalog(ClockOptions.All.Select(option => option.Definition));
        IWidgetLayout layout = new WidgetLayoutService(catalog, new SqliteWidgetLayoutStore(Path.Combine(directory, "layout.sqlite3")));

        var widgets = await layout.ListAsync();
        var widget = widgets.FirstOrDefault(instance => ClockOptions.All.Any(option => option.Definition.Key == instance.DefinitionKey));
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
