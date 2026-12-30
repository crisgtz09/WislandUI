using Microsoft.UI.Dispatching;
using WislandUI.Adapters.Sqlite.ControlCenter;
using Microsoft.UI.Xaml;
using WislandUI.Adapters.Desktop;
using WislandUI.Adapters.Memory.Widgets;
using WislandUI.Adapters.Sqlite.Widgets;
using WislandUI.Adapters.Windows.Desktop;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Application.UseCases;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Host;

public partial class App : Microsoft.UI.Xaml.Application
{
    private DesktopClockWidget? widget;
    private readonly ICleanDesktopSession cleanDesktop = new CleanDesktopSession();
    private readonly TaskbarAutoHideSession taskbar = new();
    private SystemStatusWidget? statusWidget;
    private readonly List<LiveDesktopWidget> liveWidgets = [];
    private ISystemStatus systemStatus = null!;
    private readonly IMediaSessionControl media = new WindowsMediaSessionControl();
    private MediaSessionState? mediaState;
    private bool mediaBusy;
    private int mediaTicks;
    private DesktopOrganizer? organizer;
    private readonly List<DesktopChrome> chrome = [];
    private IDesktopInfo desktop = null!;
    private StartupLayout layout = null!;
    private readonly Dictionary<string, ControlCenterPanel> panels = [];
    private SqliteControlLayouts? controlLayouts;
    private int topologyTicks;
    private bool recovering;
    private bool automaticProfile;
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
        var commandLine = Environment.GetCommandLineArgs();
        if (commandLine.Length > 1 && commandLine[1] == CleanDesktopSession.WatchdogArgument)
        {
            await Task.Run(() => CleanDesktopSession.RunWatchdog(commandLine));
            Exit();
            return;
        }
        if (commandLine.Length > 1 && commandLine[1] == TaskbarAutoHideSession.WatchdogArgument)
        {
            await Task.Run(() => TaskbarAutoHideSession.RunWatchdog(commandLine));
            Exit();
            return;
        }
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

            automaticProfile = !commandLine.Skip(1).Any(argument => argument.StartsWith("--", StringComparison.Ordinal));
            lifetimeWindow = new Window();
            desktop = new DesktopInfoService(
                new SystemClock(TimeProvider.System),
                new WindowsBatteryStatusReader(),
                new WindowsDisplayTopology());

            systemStatus = new SystemStatusService(desktop, new WindowsMemoryStatusReader());
            if ((automaticProfile && !File.Exists(Path.Combine(DataDirectory(), "taskbar-autohide.disabled"))) ||
                commandLine.Contains("--taskbar-check", StringComparer.OrdinalIgnoreCase))
            {
                if (!taskbar.TryEnable()) WriteLog("Windows taskbar auto-hide was not available.");
            }
            layout = await Task.Run(() => LoadLayoutAsync(desktop));
            if ((automaticProfile && !File.Exists(Path.Combine(DataDirectory(), "clean-desktop.disabled"))) ||
                commandLine.Contains("--clean-mode-check", StringComparer.OrdinalIgnoreCase))
            {
                if (!cleanDesktop.TryEnable()) WriteLog("Clean desktop mode was not available.");
            }
            widget = new DesktopClockWidget(desktop, layout.Widget.Placement, layout.Displays, Face, cleanDesktop.Enabled);
            widget.Refresh();
            RebuildStatus();
            tray = new DesktopTray(Stop, OpenGallery, SelectFaceAsync, MoveClockAsync);
            tray.SetFace(Face);
            tray.SetDisplays(layout.Displays, layout.Widget.Placement.MonitorId);
            tray.EnableControlCenter(OpenControlCenter);
            tray.EnableOrganization(OpenOrganizer);
            tray.EnableCleanMode(ToggleCleanMode);
            tray.EnableTaskbar(ToggleTaskbar, taskbar.Enabled, taskbar.OwnsChange);
            tray.EnableAutomaticLayout(RestoreAutomaticLayoutAsync);
            tray.EnableStatus(ToggleStatusAsync, MoveStatusAsync);
            UpdateStatusTray();
            RebuildChrome(layout.Displays);
            layout = layout with { Displays = LayoutDisplays() };
            tray.SetCleanMode(cleanDesktop.Enabled);
            if (automaticProfile) OpenDefaultControlCenter();
            if (Environment.GetCommandLineArgs().Contains("--chrome-visual-check", StringComparer.OrdinalIgnoreCase))
            {
                var capture = Path.Combine(DataDirectory(), "chrome-visual-check");
                chrome.First().Capture(capture);
                statusWidget?.Capture(capture);
            }
            timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick += OnTick;
            timer.Start();
            WriteLog("Desktop clock started.");
            if (Environment.GetCommandLineArgs().Contains("--control-center", StringComparer.OrdinalIgnoreCase))
                OpenControlCenter(layout.Displays[0].WorkArea.X, layout.Displays[0].WorkArea.Y);
            if (Environment.GetCommandLineArgs().Contains("--gallery", StringComparer.OrdinalIgnoreCase)) OpenGallery();
            if (commandLine.Contains("--organizer", StringComparer.OrdinalIgnoreCase)) OpenOrganizer(layout.Displays[0].Bounds.X, layout.Displays[0].Bounds.Y);
        }
        catch (Exception exception)
        {
            WriteLog(exception.ToString());
            DesktopTray.ShowStartupError("No se pudo iniciar el widget de escritorio. Consulta %LOCALAPPDATA%\\WislandUI\\startup.log.");
            Stop();
        }
    }

    private void ToggleTaskbar()
    {
        bool enabled = taskbar.Enabled;
        bool changed = enabled ? taskbar.TryDisable() : taskbar.TryEnable();
        tray?.SetTaskbar(taskbar.Enabled, taskbar.OwnsChange);
        if (!changed) { DesktopTray.ShowStartupError("Windows no permitió cambiar la barra de tareas."); return; }
        try
        {
            string preference = Path.Combine(DataDirectory(), "taskbar-autohide.disabled");
            if (enabled) File.WriteAllText(preference, "1");
            else if (File.Exists(preference)) File.Delete(preference);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { WriteLog(error.Message); }
    }

    private void ToggleCleanMode()
    {
        bool wasEnabled = cleanDesktop.Enabled;
        bool changed = wasEnabled ? cleanDesktop.TryDisable() : cleanDesktop.TryEnable();
        tray?.SetCleanMode(cleanDesktop.Enabled);
        if (changed)
        {
            widget?.Dispose();
            widget = null;
            RebuildStatus();
            string preference = Path.Combine(DataDirectory(), "clean-desktop.disabled");
            try
            {
                if (wasEnabled) File.WriteAllText(preference, "1");
                else if (File.Exists(preference)) File.Delete(preference);
            }
            catch (IOException error) { WriteLog(error.Message); }
            catch (UnauthorizedAccessException error) { WriteLog(error.Message); }
        }
        else DesktopTray.ShowStartupError("Windows no permitió cambiar la visibilidad de los iconos. El escritorio permanece sin cambios.");
    }

    private async Task RestoreAutomaticLayoutAsync()
    {
        try
        {
            gallery?.Close();
            var primary = layout.Displays.FirstOrDefault(d => d.IsPrimary) ?? layout.Displays.First();
            var current = layout.Widget;
            var clock = await Task.Run(async () => await layout.Store.EditAsync(current, "clock", DesktopClockWidget.DefaultPlacement(primary)));
            if (clock is null) return;
            var position = WidgetStack.TryNext(primary, layout.Extras.Select(item => item.Placement).Append(clock.Placement).ToArray(), SystemStatusArtwork.Width, SystemStatusArtwork.Height);
            var status = layout.Status;
            if (position is not null)
                status = layout.Status is { } existing
                    ? await Task.Run(async () => await layout.Store.MoveAsync(existing.Id, position))
                    : await Task.Run(async () => await layout.Store.AddAsync("system.status", position));
            layout = layout with { Widget = clock, Status = status };
            widget?.Dispose();
            widget = null;
            tray?.SetFace(Face);
            tray?.SetDisplays(layout.Displays, clock.Placement.MonitorId);
            RebuildStatus();
            UpdateStatusTray();
            OpenDefaultControlCenter();
        }
        catch (Exception error) { WriteLog(error.ToString()); DesktopTray.ShowStartupError("No se pudo restaurar el diseño automático."); }
    }

    private void OpenDefaultControlCenter()
    {
        var display = layout.Displays.FirstOrDefault(d => d.IsPrimary) ?? layout.Displays.First();
        ShowControlCenter(display.Bounds.X, display.Bounds.Y, false);
    }

    private void RebuildStatus()
    {
        statusWidget?.Dispose();
        statusWidget = null;
        foreach (var live in liveWidgets) live.Dispose();
        liveWidgets.Clear();
        if (layout.Status is { } instance)
        {
            statusWidget = new SystemStatusWidget(systemStatus, instance.Placement, layout.Displays, cleanDesktop.Enabled);
            statusWidget.Refresh();
        }
        foreach (var entry in layout.Extras)
        {
            var option = LiveWidgetOptions.All.First(x => x.Definition.Key == entry.DefinitionKey);
            var live = new LiveDesktopWidget(option.Kind, systemStatus, () => mediaState, entry.Placement, layout.Displays, cleanDesktop.Enabled);
            liveWidgets.Add(live);
            live.Refresh();
        }
    }

    private async Task<bool> ToggleLiveWidgetAsync(LiveWidgetOption option)
    {
        var existing = layout.Extras.FirstOrDefault(item => item.DefinitionKey == option.Definition.Key);
        if (existing is not null)
        {
            if (!await Task.Run(async () => await layout.Store.RemoveAsync(existing.Id))) throw new InvalidOperationException("No se pudo quitar el widget.");
            layout = layout with { Extras = layout.Extras.Where(item => item.Id != existing.Id).ToArray() };
        }
        else
        {
            var monitor = WidgetViewport.Find(layout.Widget.Placement.MonitorId, layout.Displays) ?? layout.Displays.First();
            var occupied = layout.Extras.Select(item => item.Placement).Append(layout.Widget.Placement).ToList();
            if (layout.Status is { } status) occupied.Add(status.Placement);
            var placement = WidgetStack.TryNext(monitor, occupied, option.Width, option.Height)
                ?? throw new InvalidOperationException("No hay espacio libre para este widget en la pantalla.");
            var added = await Task.Run(async () => await layout.Store.AddAsync(option.Definition.Key, placement));
            layout = layout with { Extras = layout.Extras.Append(added).ToArray() };
        }
        RebuildStatus();
        return existing is null;
    }

    private void UpdateStatusTray() => tray?.SetStatus(layout.Status?.Placement.MonitorId, layout.Displays);

    private async Task ToggleStatusAsync()
    {
        try
        {
            if (layout.Status is { } existing)
            {
                if (await Task.Run(async () => await layout.Store.RemoveAsync(existing.Id)))
                    layout = layout with { Status = null };
            }
            else
            {
                var primary = layout.Displays.FirstOrDefault(display => display.IsPrimary) ?? layout.Displays.First();
                var placement = WidgetStack.TryNext(primary, layout.Extras.Select(item => item.Placement).Append(layout.Widget.Placement).ToArray(), SystemStatusArtwork.Width, SystemStatusArtwork.Height)
                    ?? throw new InvalidOperationException("No hay espacio libre para el widget de estado.");
                var added = await Task.Run(async () => await layout.Store.AddAsync("system.status", placement));
                layout = layout with { Status = added };
            }
            RebuildStatus();
            UpdateStatusTray();
        }
        catch (Exception exception)
        {
            WriteLog(exception.ToString());
            DesktopTray.ShowStartupError("No se pudo actualizar el widget de estado.");
        }
    }

    private async Task MoveStatusAsync(DisplayInfo destination)
    {
        if (layout.Status is not { } existing) return;
        try
        {
            var placement = WidgetStack.TryNext(destination, layout.Extras.Select(item => item.Placement).Append(layout.Widget.Placement).ToArray(), existing.Placement.Width, existing.Placement.Height)
                ?? throw new InvalidOperationException("No hay espacio libre en esa pantalla.");
            var moved = await Task.Run(async () => await layout.Store.MoveAsync(existing.Id, placement));
            if (moved is null || tray is null) return;
            layout = layout with { Status = moved };
            RebuildStatus();
            UpdateStatusTray();
        }
        catch (Exception exception)
        {
            WriteLog(exception.ToString());
            DesktopTray.ShowStartupError("No se pudo mover el widget de estado.");
        }
    }

    private IReadOnlyList<DisplayInfo> LayoutDisplays() => desktop.GetDisplays()
        .Select(display => chrome.FirstOrDefault(surface => surface.MatchesDisplay(display))?.WithoutOwnReservations(display) ?? display).ToArray();

    private void RebuildChrome(IReadOnlyList<DisplayInfo> displays)
    {
        CloseChrome();
        foreach (var display in displays.OrderByDescending(item => item.IsPrimary))
            chrome.Add(new DesktopChrome(display, desktop, OpenControlCenter, OpenGallery, OpenOrganizer, () => _ = ToggleMediaAsync()));
        foreach (var surface in chrome) { surface.SetMedia(mediaState); surface.Refresh(); }
    }

    private async Task RefreshMediaAsync()
    {
        if (mediaBusy) return;
        mediaBusy = true;
        try
        {
            mediaState = await media.ReadAsync();
            foreach (var surface in chrome) surface.SetMedia(mediaState);
        }
        catch (Exception exception) { WriteLog(exception.ToString()); }
        finally { mediaBusy = false; }
    }

    private async Task ToggleMediaAsync()
    {
        if (mediaBusy) return;
        mediaBusy = true;
        try { await media.ExecuteAsync(MediaCommand.TogglePlayback); }
        catch (Exception exception) { WriteLog(exception.ToString()); }
        finally { mediaBusy = false; }
        await RefreshMediaAsync();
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
        gallery?.Close();
        if (organizer is { IsDisposed: false }) { organizer.Dispose(); organizer = null; return; }
        organizer = new DesktopOrganizer(display, new DesktopOrganizationService(new WindowsDesktopItemReader()), VisualCaptureDirectory());
        organizer.Show();
        organizer.Activate();
    }

    private void OpenControlCenter(int x, int y) => ShowControlCenter(x, y, true);

    private void ShowControlCenter(int x, int y, bool activate)
    {
        try
        {
            var displays = LayoutDisplays();
            var display = displays.FirstOrDefault(d => x >= d.Bounds.X && y >= d.Bounds.Y &&
                x < (long)d.Bounds.X + d.Bounds.Width && y < (long)d.Bounds.Y + d.Bounds.Height)
                ?? displays.First();
            if (!panels.TryGetValue(display.Id, out var panel) || panel.Closed)
            {
                controlLayouts ??= new SqliteControlLayouts(Path.Combine(DataDirectory(), "layout.sqlite3"));
                string? capture = Environment.GetCommandLineArgs().Contains("--control-visual-check", StringComparer.OrdinalIgnoreCase)
                    ? Path.Combine(DataDirectory(), "chrome-visual-check") : null;
                panels[display.Id] = panel = new ControlCenterPanel(display, controlLayouts, desktop, new WindowsAudioVolume(), media, capture);
            }
            if (activate) panel.Open(); else panel.SetDesktopVisible(DesktopChrome.IsDesktopForeground());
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
        organizer?.Dispose();
        organizer = null;
        if (gallery is null)
        {
            gallery = new ClockGallery(layout.Widget, layout.Displays, SaveEditAsync, layout.Extras.Select(item => item.DefinitionKey).ToArray(),
                ToggleLiveWidgetAsync, () => { widget?.Dispose(); widget = null; }, systemStatus, () => mediaState, VisualCaptureDirectory());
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
            if (++mediaTicks >= 5) { mediaTicks = 0; _ = RefreshMediaAsync(); }
            bool wasClean = cleanDesktop.Enabled;
            cleanDesktop.Refresh();
            taskbar.Refresh();
            tray?.SetTaskbar(taskbar.Enabled, taskbar.OwnsChange);
            if (wasClean != cleanDesktop.Enabled)
            {
                tray?.SetCleanMode(cleanDesktop.Enabled);
                widget?.Dispose();
                widget = null;
                RebuildStatus();
            }
            foreach (var surface in chrome) surface.Refresh();
            bool desktopVisible = DesktopChrome.IsDesktopForeground();
            foreach (var panel in panels.Values) panel.SetDesktopVisible(desktopVisible);
            if (++topologyTicks >= 5 || (gallery is null && widget is null))
            {
                topologyTicks = 0;
                var displays = LayoutDisplays();
                if (!layout.Displays.SequenceEqual(displays))
                {
                    bool topologyChanged = displays.Count != chrome.Count || displays.Any(display => !chrome.Any(surface => surface.MatchesDisplay(display)));
                    widget?.Dispose();
                    widget = null;
                    layout = layout with { Displays = displays };
                    if (topologyChanged)
                    {
                        gallery?.Close();
                        ClosePanels();
                        organizer?.Dispose();
                        organizer = null;
                        CloseChrome();
                        displays = desktop.GetDisplays();
                        RebuildChrome(displays);
                        displays = LayoutDisplays();
                        layout = layout with { Displays = displays };
                    }
                    RebuildStatus();
                    tray?.SetDisplays(displays, layout.Widget.Placement.MonitorId);
                    UpdateStatusTray();
                    if (topologyChanged && automaticProfile) OpenDefaultControlCenter();
                }
            }

            if (layout.Status is not null && statusWidget is null) RebuildStatus();
            statusWidget?.Refresh();
            foreach (var live in liveWidgets) live.Refresh();
            if (gallery?.EditingClock != true)
            {
                widget ??= new DesktopClockWidget(desktop, layout.Widget.Placement, layout.Displays, Face, cleanDesktop.Enabled);
                widget.Refresh();
            }
            if (recovering) WriteLog("Desktop clock restored.");
            recovering = false;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            widget?.Dispose();
            widget = null;
            statusWidget?.Dispose();
            statusWidget = null;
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
        cleanDesktop.Dispose();
        CloseChrome();
        taskbar.Dispose();
        organizer?.Dispose();
        organizer = null;
        ClosePanels();
        timer?.Stop();
        if (timer is not null) timer.Tick -= OnTick;
        timer = null;
        gallery?.Close();
        tray?.Dispose();
        tray = null;
        statusWidget?.Dispose();
        statusWidget = null;
        foreach (var live in liveWidgets) live.Dispose();
        liveWidgets.Clear();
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
        var catalog = new InMemoryWidgetCatalog(ClockOptions.All.Select(option => option.Definition).Concat(LiveWidgetOptions.All.Select(option => option.Definition)).Append(new WidgetDefinition("system.status", 220, 100)));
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
            if (display is not null)
                widget = await layout.MoveAsync(widget.Id, DesktopClockWidget.DefaultPlacement(display)) ?? widget;
        }
        else if (WidgetViewport.Find(widget.Placement.MonitorId, displays) is { } connected &&
                 connected.Id != widget.Placement.MonitorId)
        {
            var old = widget.Placement;
            var migrated = new WidgetPlacement(connected.Id, old.X, old.Y, old.Width, old.Height);
            widget = await layout.MoveAsync(widget.Id, migrated) ?? widget;
        }

        var clockDisplay = WidgetViewport.Find(widget.Placement.MonitorId, displays);
        if (clockDisplay is not null && widget.Placement is { Y: 24, Width: 328, Height: 120 } oldClock &&
            oldClock.X == Math.Max(0, (int)Math.Floor(clockDisplay.WorkArea.Width / clockDisplay.Scale) - 352))
            widget = await layout.MoveAsync(widget.Id, DesktopClockWidget.DefaultPlacement(clockDisplay)) ?? widget;

        var status = widgets.FirstOrDefault(instance => instance.DefinitionKey == "system.status");
        string initialized = Path.Combine(directory, "desktop-profile-v3.initialized");
        if (!File.Exists(initialized))
        {
            if (widget.Placement.Y < DesktopSurfaceLayout.TopInset)
            {
                var monitor = WidgetViewport.Find(widget.Placement.MonitorId, displays) ?? primary;
                var safe = new WidgetPlacement(monitor.Id, Math.Max(16, widget.Placement.X), 68, widget.Placement.Width, widget.Placement.Height);
                widget = await layout.MoveAsync(widget.Id, safe) ?? widget;
            }
            var placement = WidgetStack.TryNext(primary, [widget.Placement], SystemStatusArtwork.Width, SystemStatusArtwork.Height);
            if (status is null && placement is not null) status = await layout.AddAsync("system.status", placement);
            else if (status is not null && placement is not null && status.Placement.MonitorId == widget.Placement.MonitorId &&
                status.Placement.X < (long)widget.Placement.X + widget.Placement.Width &&
                (long)status.Placement.X + status.Placement.Width > widget.Placement.X &&
                status.Placement.Y < (long)widget.Placement.Y + widget.Placement.Height &&
                (long)status.Placement.Y + status.Placement.Height > widget.Placement.Y)
                status = await layout.MoveAsync(status.Id, placement) ?? status;
            Directory.CreateDirectory(directory);
            File.WriteAllText(initialized, "1");
        }
        var extras = widgets.Where(instance => LiveWidgetOptions.All.Any(option => option.Definition.Key == instance.DefinitionKey)).ToList();
        string liveProfile = Path.Combine(directory, "widgets-v4.initialized");
        if (!File.Exists(liveProfile))
        {
            var occupied = extras.Select(item => item.Placement).Append(widget.Placement).ToList();
            if (status is not null) occupied.Add(status.Placement);
            foreach (var option in LiveWidgetOptions.All.Where(option => option.Kind is LiveWidgetKind.Calendar or LiveWidgetKind.Media))
            {
                if (extras.Any(item => item.DefinitionKey == option.Definition.Key)) continue;
                var placement = WidgetStack.TryNext(primary, occupied, option.Width, option.Height);
                if (placement is null) continue;
                var added = await layout.AddAsync(option.Definition.Key, placement);
                extras.Add(added); occupied.Add(added.Placement);
            }
            Directory.CreateDirectory(directory);
            File.WriteAllText(liveProfile, "1");
        }
        return new StartupLayout(widget, status, extras, displays, layout);
    }

    private static string? VisualCaptureDirectory() =>
        Environment.GetCommandLineArgs().Contains("--panel-visual-check", StringComparer.OrdinalIgnoreCase)
            ? Path.Combine(DataDirectory(), "chrome-visual-check") : null;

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

    private sealed record StartupLayout(WidgetInstance Widget, WidgetInstance? Status, IReadOnlyList<WidgetInstance> Extras, IReadOnlyList<DisplayInfo> Displays, IWidgetLayout Store);
}


