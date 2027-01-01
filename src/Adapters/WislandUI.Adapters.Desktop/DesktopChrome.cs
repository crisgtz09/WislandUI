using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using Windows.UI.ViewManagement;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

public sealed class DesktopChrome : IDisposable
{
    private readonly ChromeWindow bar;
    private readonly ChromeWindow dock;
    private readonly IDesktopInfo desktop;
    private readonly List<DockEntry> apps;
    private readonly ToolTip dockTip = new() { InitialDelay = 450, ReshowDelay = 100, AutoPopDelay = 3000 };
    private int hoverIndex = -1;
    private int runningTicks;
    private readonly DisplayInfo display;
    private readonly Action<int, int> openControls;
    private readonly Action openGallery;
    private readonly Action<int, int> openOrganizer;
    private readonly Action toggleMedia;
    private MediaSessionState? media;
    private readonly UISettings theme = new();
    private int ticks;
    private bool light;
    private bool disposed;
    private bool refreshingApps;
    private bool autoHideTaskbar;
    private bool? barVisible;
    private bool? dockVisible;
    private readonly AppBarReservation topReservation, bottomReservation;
    private readonly ContextMenuStrip tasks = new(), trayMenu = new();
    private readonly System.Windows.Forms.Timer visibilityTimer = new() { Interval = 100 };

    public DesktopChrome(DisplayInfo display, IDesktopInfo desktop, Action<int, int> openControls, Action openGallery, Action<int, int> openOrganizer, Action toggleMedia)
    {
        this.display = display;
        this.desktop = desktop;
        this.openControls = openControls;
        this.openGallery = openGallery;
        this.openOrganizer = openOrganizer;
        this.toggleMedia = toggleMedia;
        light = theme.GetColorValue(UIColorType.Background).G > 127;
        apps = DiscoverApps();
        var work = display.WorkArea;
        int pad = Px(10);
        int barWidth = Math.Max(1, display.Bounds.Width);
        int barHeight = Px(44);
        bar = new ChromeWindow(new Rectangle(display.Bounds.X, display.Bounds.Y, barWidth, barHeight),
            0, "WislandUI - Barra superior", DrawBar, BarClick);
        int dockWidth = Math.Min(work.Width, Px(24 + apps.Count * 60));
        int dockHeight = Px(70);
        dock = new ChromeWindow(new Rectangle(work.X + (work.Width - dockWidth) / 2,
            work.Y + Math.Max(0, work.Height - dockHeight - pad), dockWidth, dockHeight),
            Px(24), "WislandUI - Dock", DrawDock, DockClick);
        dock.MouseMove += (_, eventArgs) => SetDockHover(DockIndex(eventArgs.Location));
        dock.MouseLeave += (_, _) => SetDockHover(-1);
        bar.SetFrost(display.Bounds);
        dock.SetFrost(display.Bounds);
        topReservation = new AppBarReservation(bar.Handle, display.Bounds, false, barHeight, rect =>
        { bar.Bounds = rect; bar.SetFrost(display.Bounds); });
        bar.Reservation = topReservation;
        bottomReservation = new AppBarReservation(dock.Handle, display.Bounds, true, dockHeight + 2 * pad, rect =>
        {
            int width = Math.Min(rect.Width, Px(24 + apps.Count * 60));
            dock.Bounds = new Rectangle(rect.X + (rect.Width - width) / 2, rect.Y + Math.Max(0, (rect.Height - dockHeight) / 2), width, Math.Min(rect.Height, dockHeight));
            dock.SetFrost(display.Bounds);
        });
        dock.Reservation = bottomReservation;
        RefreshRunning();
        visibilityTimer.Tick += (_, _) => RefreshVisibility();
        visibilityTimer.Start();
    }

    private int Px(double value) => Math.Max(1, (int)Math.Round(value * display.Scale));
    private GlassMaterial Material(Bitmap? frost) => new(light,
        frost is null ? (byte)226 : (byte)104);

    public void Refresh(bool autoHideTaskbar)
    {
        if (disposed) return;
        this.autoHideTaskbar = autoHideTaskbar;
        light = theme.GetColorValue(UIColorType.Background).G > 127;
        RefreshVisibility();
        if (++runningTicks >= 5) { runningTicks = 0; RefreshRunning(); }
        if (++ticks >= 2)
        {
            ticks = 0;
            bar.Invalidate();
            dock.Invalidate();
        }
    }

    public bool MatchesDisplay(DisplayInfo current) => display.Id == current.Id && display.Bounds == current.Bounds && display.Dpi == current.Dpi;

    public DisplayInfo WithoutOwnReservations(DisplayInfo current)
    {
        var work = current.WorkArea;
        int top = topReservation.Bounds is { } t && work.Y == t.Bottom ? t.Top : work.Y;
        int bottom = bottomReservation.Bounds is { } b && work.Y + work.Height == b.Top ? b.Bottom : work.Y + work.Height;
        return new DisplayInfo(current.Id, current.Bounds, new PixelBounds(work.X, top, work.Width, Math.Max(1, bottom - top)), current.IsPrimary, current.DeviceName, current.Dpi);
    }

    private void RefreshVisibility()
    {
        var foreground = GetForegroundWindow();
        bool desktopVisible = IsDesktopForeground();
        bool hasFrame = DwmGetWindowAttribute(foreground, 9, out var rect, Marshal.SizeOf<WindowRect>()) == 0 || GetWindowRect(foreground, out rect);
        var frame = hasFrame ? Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom) : Rectangle.Empty;
        bool barAvailable = topReservation.Bounds is not null && hasFrame && !frame.IntersectsWith(bar.Bounds);
        bool dockAvailable = bottomReservation.Bounds is not null && hasFrame && !frame.IntersectsWith(dock.Bounds);
        ShowSurface(bar, ref barVisible, desktopVisible || barAvailable, topReservation.Bounds is not null && (desktopVisible || barAvailable));
        bool showDock = (desktopVisible || dockAvailable) && !(autoHideTaskbar && NativeTaskbarVisibility.CoversBottomEdge(display));
        ShowSurface(dock, ref dockVisible, showDock, bottomReservation.Bounds is not null && showDock);
    }

    private static void ShowSurface(ChromeWindow window, ref bool? shown, bool visible, bool raised)
    {
        if (window.TopMost != raised) window.TopMost = raised;
        if (shown == visible) return;
        if (visible) window.Show(); else window.Hide();
        shown = visible;
    }

    public void SetMedia(MediaSessionState? value)
    {
        if (media == value) return;
        media = value;
        bar.Invalidate();
    }

    public void Capture(string directory)
    {
        Directory.CreateDirectory(directory);
        bar.RenderTo(Path.Combine(directory, "top-bar.png"));
        dock.RenderTo(Path.Combine(directory, "dock.png"));
    }

    private void DrawBar(Graphics g, Rectangle area, Bitmap? frost)
    {
        var material = Material(frost);
        material.Paint(g, new RectangleF(0, 0, area.Width, area.Height), 1, frost);
        using (var underline = new Pen(Color.FromArgb(55, material.Ink), 1))
            g.DrawLine(underline, 0, area.Height - 1, area.Width, area.Height - 1);
        using var ink = new SolidBrush(material.Ink);
        using var font = new Font("Segoe UI Semibold", Px(13), GraphicsUnit.Pixel);
        using var detail = new Font("Segoe UI", Px(12), GraphicsUnit.Pixel);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        using var left = new StringFormat { LineAlignment = StringAlignment.Center };
        if (area.Width > Px(420))
        {
            g.DrawString("Aplicaciones", font, ink, new RectangleF(Px(16), 0, Px(95), area.Height), left);
            g.DrawString("Widgets", detail, ink, new RectangleF(Px(112), 0, Px(82), area.Height), center);
            if (area.Width > Px(650))
                g.DrawString("Escritorio", detail, ink, new RectangleF(Px(205), 0, Px(100), area.Height), center);
        }
        BatteryStatus? battery = null;
        try { battery = desktop.GetBatteryStatus(); }
        catch (System.ComponentModel.Win32Exception) { }
        string status = battery?.IsPresent == true && battery.Percentage is int v ? $"{v}%   ·   " : "";
        var now = desktop.GetLocalTime();
        status += now.ToString("HH:mm");
        if (media is { } session && area.Width > Px(920))
        {
            var bounds = new RectangleF(area.Width / 2f - Px(125), Px(5), Px(250), area.Height - Px(10));
            using var mediaPill = GlassMaterial.Rounded(bounds, Px(12));
            using var mediaTint = new SolidBrush(Color.FromArgb(38, material.Ink));
            g.FillPath(mediaTint, mediaPill);
            using var cut = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            string description = string.IsNullOrWhiteSpace(session.Artist) ? session.Title : $"{session.Title} · {session.Artist}";
            g.DrawString(description, detail, ink, new RectangleF(bounds.X + Px(12), bounds.Y, bounds.Width - Px(42), bounds.Height), cut);
            g.DrawString(session.Playing ? "Ⅱ" : "▶", font, ink,
                new RectangleF(bounds.Right - Px(30), bounds.Y, Px(25), bounds.Height), center);
        }
        else if (area.Width > Px(760))
            g.DrawString(now.ToString("ddd d MMM"), detail, ink,
                new RectangleF(area.Width / 2f - Px(80), 0, Px(160), area.Height), center);
        g.DrawString(status, font, ink, new RectangleF(Math.Max(0, area.Width - Px(378)), 0,
            Math.Min(area.Width, Px(130)), area.Height), right);
        using var highlight = new SolidBrush(Color.FromArgb(28, material.Ink));
        if (area.Width >= Px(650))
        {
            using var trayPill = GlassMaterial.Rounded(new RectangleF(area.Width - Px(242), Px(5), Px(108), area.Height - Px(10)), Px(12));
            g.FillPath(highlight, trayPill);
            g.DrawString("⌃ Bandeja", detail, ink, new RectangleF(area.Width - Px(242), 0, Px(108), area.Height), center);
        }
        using var pill = GlassMaterial.Rounded(new RectangleF(area.Width - Px(124), Px(5), Px(114), area.Height - Px(10)), Px(12));
        g.FillPath(highlight, pill);
        g.DrawString("Controles", detail, ink, new RectangleF(area.Width - Px(108), 0, Px(88), area.Height), center);
        using var pen = new Pen(material.Ink, Px(1));
        int gx = area.Width - Px(113);
        int gy = area.Height / 2;
        g.DrawLine(pen, gx, gy - Px(4), gx + Px(11), gy - Px(4));
        g.DrawLine(pen, gx, gy + Px(4), gx + Px(11), gy + Px(4));
        g.FillEllipse(ink, gx + Px(3), gy - Px(6), Px(4), Px(4));
        g.FillEllipse(ink, gx + Px(6), gy + Px(2), Px(4), Px(4));
    }

    private static void PaintGlass(Graphics graphics, Rectangle area, int radius, GlassMaterial material, Bitmap? frost)
    {
        var bounds = new RectangleF(1, 1, area.Width - 2, area.Height - 2);
        material.Paint(graphics, bounds, radius, frost);
        using var path = GlassMaterial.Rounded(bounds, radius);
        using var sheen = new LinearGradientBrush(bounds, Color.FromArgb(78, Color.White),
            Color.FromArgb(24, Color.Black), LinearGradientMode.Vertical)
        {
            InterpolationColors = new ColorBlend
            {
                Positions = [0, .18f, .50f, .85f, 1],
                Colors = [Color.FromArgb(88, Color.White), Color.FromArgb(24, Color.White),
                    Color.Transparent, Color.FromArgb(14, Color.Black), Color.FromArgb(42, Color.White)]
            }
        };
        graphics.FillPath(sheen, path);
        using var rim = new Pen(Color.FromArgb(100, Color.White), 1);
        graphics.DrawPath(rim, path);
    }

    private void BarClick(Point point)
    {
        if (point.X >= bar.ClientSize.Width - Px(130))
            openControls(display.Bounds.X + display.Bounds.Width - 1, display.WorkArea.Y);
        else if (bar.ClientSize.Width >= Px(650) && point.X >= bar.ClientSize.Width - Px(246)) OpenTray();
        else if (point.X < Px(112)) OpenTasks(WindowsTaskWindows.List(), new Point(bar.Left + Px(10), bar.Bottom));
        else if (point.X < Px(205)) openGallery();
        else if (bar.ClientSize.Width > Px(650) && point.X < Px(305)) openOrganizer(display.Bounds.X, display.Bounds.Y);
        else if (media?.CanToggle == true && bar.ClientSize.Width > Px(920) &&
            Math.Abs(point.X - bar.ClientSize.Width / 2f) <= Px(125)) toggleMedia();
    }

    private void DrawDock(Graphics g, Rectangle area, Bitmap? frost)
    {
        if (area.Width <= 2 || area.Height <= 2) return;
        var material = Material(frost);
        PaintGlass(g, area, Px(23), material, frost);
        if (apps.Count == 0) return;
        float slot = (area.Width - Px(16)) / (float)apps.Count;
        for (int i = 0; i < apps.Count; i++)
        {
            var item = apps[i];
            float mid = Px(8) + slot * (i + .5f);
            bool hovered = i == hoverIndex;
            int size = Math.Max(1, Math.Min(Px(hovered ? 50 : 44), (int)slot - Px(6)));
            int x = (int)(mid - size / 2f);
            int y = Math.Max(1, (area.Height - size) / 2 - Px(3));
            if (hovered)
            {
                using var glow = new SolidBrush(Color.FromArgb(25, material.Ink));
                float width = Math.Max(2, slot - Px(4));
                using var tile = GlassMaterial.Rounded(new RectangleF(mid - width / 2, Px(4), width, area.Height - Px(8)),
                    Math.Min(Px(14), width / 2));
                g.FillPath(glow, tile);
            }
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            try { g.DrawImage(item.Icon, new Rectangle(x, y, size, size)); }
            catch (Exception error) when (PaintDiagnostics.IsRecoverable(error))
            {
                PaintDiagnostics.Record("Dock icon: " + item.Label, error);
                g.DrawIcon(SystemIcons.Application, new Rectangle(x, y, size, size));
            }
            if (item.Windows.Count > 0)
            {
                using var indicator = new SolidBrush(material.Ink);
                g.FillEllipse(indicator, mid - Px(2), area.Height - Px(8), Px(4), Px(4));
            }
        }
    }

    private int DockIndex(Point point)
    {
        if (apps.Count == 0) return -1;
        float slot = (dock.ClientSize.Width - Px(16)) / (float)apps.Count;
        if (slot <= 0) return -1;
        int index = (int)Math.Floor((point.X - Px(8)) / slot);
        return index >= 0 && index < apps.Count ? index : -1;
    }

    private void SetDockHover(int index)
    {
        if (hoverIndex == index) return;
        hoverIndex = index;
        dockTip.SetToolTip(dock, index >= 0 ? apps[index].Label : "");
        dock.Invalidate();
    }

    private void RefreshRunning()
    {
        if (disposed || refreshingApps) return;
        refreshingApps = true;
        try { RefreshRunningCore(); }
        finally { refreshingApps = false; }
    }

    private void RefreshRunningCore()
    {
        var windows = WindowsTaskWindows.List();
        foreach (var item in apps)
        {
            item.Windows.Clear();
            item.Windows.AddRange(windows.Where(window => string.Equals(window.ProcessName, item.ProcessName, StringComparison.OrdinalIgnoreCase)));
        }
        foreach (var item in apps.Where(item => !item.Pinned && item.Windows.Count == 0).ToArray()) { apps.Remove(item); item.Icon.Dispose(); }
        foreach (var group in windows.Where(window => !string.IsNullOrEmpty(window.Path) &&
            !apps.Any(item => string.Equals(item.ProcessName, window.ProcessName, StringComparison.OrdinalIgnoreCase))).GroupBy(window => window.ProcessName, StringComparer.OrdinalIgnoreCase))
        {
            if (apps.Count >= 20) break;
            var first = group.First();
            var entry = new DockEntry(first.Path, first.ProcessName, first.ProcessName, ReadIcon(first.Path), false);
            entry.Windows.AddRange(group);
            apps.Add(entry);
        }
        if (hoverIndex >= apps.Count) SetDockHover(-1);
        if (bottomReservation.Bounds is { } rect)
        {
            int width = Math.Min(rect.Width, Px(24 + apps.Count * 60));
            if (dock.Width != width)
            { dock.Bounds = new Rectangle(rect.X + (rect.Width - width) / 2, dock.Top, width, dock.Height); dock.SetFrost(display.Bounds); }
        }
        dock.Invalidate();
    }

    private void OpenTasks(IReadOnlyList<TaskWindow> windows, Point position)
    {
        ClearTaskItems();
        foreach (var window in windows)
        {
            var item = new ToolStripMenuItem(window.Title);
            if (!string.IsNullOrEmpty(window.Path)) { using var image = ReadIcon(window.Path); item.Image = new Bitmap(image, 20, 20); }
            item.Click += (_, _) => WindowsTaskWindows.Activate(window.Handle);
            tasks.Items.Add(item);
        }
        if (tasks.Items.Count == 0) tasks.Items.Add(new ToolStripMenuItem("No hay ventanas abiertas") { Enabled = false });
        tasks.Show(position);
    }

    private void ClearTaskItems()
    {
        while (tasks.Items.Count > 0)
        {
            var item = tasks.Items[0];
            tasks.Items.RemoveAt(0);
            var image = item.Image;
            item.Image = null;
            item.Dispose();
            image?.Dispose();
        }
    }

    private void OpenTray()
    {
        if (trayMenu.Items.Count == 0)
        {
            trayMenu.Items.Add("Bandeja original de Windows", null, (_, _) => WindowsTaskWindows.ShellShortcut(0x42));
            trayMenu.Items.Add("Red y sonido", null, (_, _) => WindowsTaskWindows.ShellShortcut(0x41));
            trayMenu.Items.Add("Notificaciones y calendario", null, (_, _) => WindowsTaskWindows.ShellShortcut(0x4E));
            trayMenu.Items.Add("Bluetooth", null, (_, _) => WindowsTaskWindows.Open("ms-settings:bluetooth"));
            trayMenu.Items.Add("Batería y energía", null, (_, _) => WindowsTaskWindows.Open("ms-settings:powersleep"));
        }
        trayMenu.Show(new Point(Math.Max(bar.Left, bar.Right - Px(242)), bar.Bottom));
    }

    private void DockClick(Point point)
    {
        int index = DockIndex(point);
        if (index < 0) return;
        var item = apps[index];
        RefreshRunning();
        if (!apps.Contains(item)) return;
        if (item.Windows.Count == 1) WindowsTaskWindows.Activate(item.Windows[0].Handle);
        else if (item.Windows.Count > 1) OpenTasks(item.Windows, new Point(dock.Left + point.X, dock.Top - Px(140)));
        else if (item.Pinned) WindowsTaskWindows.Open(item.Target);
    }

    private static List<DockEntry> DiscoverApps()
    {
        var entries = new List<DockEntry>();
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        entries.Add(new DockEntry(explorer, "Archivos", "explorer", ReadIcon(explorer)));
        string pinned = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar");
        foreach (string shortcut in ReadShortcuts(pinned, false)) AddShortcut(shortcut);
        string[] preferred = ["Microsoft Edge", "Google Chrome", "Firefox", "Brave", "Brave Browser", "Windows Terminal",
            "Visual Studio Code", "AnyDesk", "RustDesk", "WinSCP", "Telegram Desktop", "WhatsApp", "Spotify",
            "PowerShell", "Windows PowerShell", "Calculadora", "Calculator", "Bloc de notas", "Notepad"];
        var shortcuts = ReadShortcuts(Environment.GetFolderPath(Environment.SpecialFolder.Programs), true)
            .Concat(ReadShortcuts(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), true)).ToArray();
        foreach (string name in preferred)
        {
            var match = shortcuts.FirstOrDefault(path => Path.GetFileNameWithoutExtension(path).Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match is not null) AddShortcut(match);
        }
        var taskManager = Path.Combine(Environment.SystemDirectory, "Taskmgr.exe");
        if (entries.Count < 12 && File.Exists(taskManager) && !entries.Any(item => item.ProcessName == "Taskmgr"))
            entries.Add(new DockEntry(taskManager, "Procesos", "Taskmgr", ReadIcon(taskManager)));
        return entries;

        void AddShortcut(string shortcut)
        {
            string label = Path.GetFileNameWithoutExtension(shortcut);
            string[] explorerNames = ["File Explorer", "Windows Explorer", "Explorer", "Explorador de archivos", "Explorador de Windows"];
            if (explorerNames.Contains(label, StringComparer.OrdinalIgnoreCase) ||
                entries.Count >= 12 || entries.Any(item => StringComparer.OrdinalIgnoreCase.Equals(item.Target, shortcut) ||
                    StringComparer.OrdinalIgnoreCase.Equals(item.Label, label))) return;
            string? target = ResolveShortcutTarget(shortcut);
            string? processName = target is not null && Path.GetExtension(target).Equals(".exe", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileNameWithoutExtension(target) : null;
            if (processName is not null && entries.Any(item => StringComparer.OrdinalIgnoreCase.Equals(item.ProcessName, processName))) return;
            entries.Add(new DockEntry(shortcut, label, processName, ReadIcon(shortcut)));
        }
    }

    private static string[] ReadShortcuts(string root, bool recursive)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return [];
        try
        {
            return Directory.EnumerateFiles(root, "*.lnk", new EnumerationOptions { RecurseSubdirectories = recursive,
                IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    private static string? ResolveShortcutTarget(string shortcut)
    {
        object? shell = null;
        object? link = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is not null)
            {
                shell = Activator.CreateInstance(shellType);
                if (shell is not null)
                {
                    link = ((dynamic)shell).CreateShortcut(shortcut);
                    string target = ((dynamic)link!).TargetPath;
                    if (File.Exists(target)) return target;
                }
            }
        }
        catch (Exception error) when (error is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
        finally
        {
            if (link is not null && Marshal.IsComObject(link)) Marshal.FinalReleaseComObject(link);
            if (shell is not null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
        }
        return null;
    }

    internal static Bitmap ReadIcon(string path)
    {
        var result = SHGetFileInfo(path, 0, out var indexed, (uint)Marshal.SizeOf<ShellFileInfo>(), 0x4000);
        if (result != IntPtr.Zero)
        {
            foreach (int size in new[] { 4, 2 })
            {
                Guid iid = new("46EB5926-582E-4017-9FDF-E8998DAA0950");
                if (SHGetImageList(size, ref iid, out var list) < 0 || list == IntPtr.Zero) continue;
                try
                {
                    var table = Marshal.ReadIntPtr(list);
                    var getIcon = Marshal.GetDelegateForFunctionPointer<GetImageListIcon>(Marshal.ReadIntPtr(table, 10 * IntPtr.Size));
                    if (getIcon(list, indexed.IconIndex, 1, out var handle) >= 0 && handle != IntPtr.Zero)
                    {
                        try { using var icon = (Icon)Icon.FromHandle(handle).Clone(); return icon.ToBitmap(); }
                        finally { DestroyIcon(handle); }
                    }
                }
                finally { Marshal.Release(list); }
            }
        }
        result = SHGetFileInfo(path, 0, out var info, (uint)Marshal.SizeOf<ShellFileInfo>(), 0x100);
        if (result != IntPtr.Zero && info.Icon != IntPtr.Zero)
        {
            try { using var icon = (Icon)Icon.FromHandle(info.Icon).Clone(); return icon.ToBitmap(); }
            finally { DestroyIcon(info.Icon); }
        }
        return SystemIcons.Application.ToBitmap();
    }

    public static bool IsDesktopForeground()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero) return true;
        GetWindowThreadProcessId(window, out uint owner);
        if (owner == (uint)Environment.ProcessId) return true;
        var name = new StringBuilder(128);
        GetClassName(window, name, name.Capacity);
        return name.ToString() is "Progman" or "WorkerW" or "SHELLDLL_DefView" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        visibilityTimer.Stop();
        visibilityTimer.Dispose();
        topReservation.Dispose();
        bottomReservation.Dispose();
        ClearTaskItems();
        tasks.Dispose();
        trayMenu.Dispose();
        bar.Dispose();
        dockTip.Dispose();
        dock.Dispose();
        foreach (var app in apps) app.Icon.Dispose();
    }

    private sealed record DockEntry(string Target, string Label, string? ProcessName, Bitmap Icon, bool Pinned = true)
    {
        public List<TaskWindow> Windows { get; } = [];
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public IntPtr Icon;
        public int IconIndex;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string path, uint attributes, out ShellFileInfo info, uint size, uint flags);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetImageListIcon(IntPtr self, int index, uint flags, out IntPtr icon);
    [DllImport("shell32.dll", EntryPoint = "SHGetImageList")] private static extern int SHGetImageList(int size, ref Guid iid, out IntPtr list);
    [StructLayout(LayoutKind.Sequential)] private struct WindowRect { public int Left, Top, Right, Bottom; }
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out WindowRect value, int size);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out WindowRect rect);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int size);

    private sealed class ChromeWindow : Form
    {
        private readonly Action<Graphics, Rectangle, Bitmap?> paint;
        private readonly WallpaperBackdrop backdrop;
        private readonly int cornerRadius;
        internal AppBarReservation? Reservation;

        public ChromeWindow(Rectangle bounds, int radius, string title, Action<Graphics, Rectangle, Bitmap?> paint, Action<Point> click)
        {
            backdrop = new(WallpaperFrost.Load, Invalidate, title);
            this.paint = paint;
            cornerRadius = radius;
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Bounds = bounds;
            UpdateRegion();
            MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) click(e.Location); };
        }

        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080;
                return cp;
            }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateRegion(); }
        private void UpdateRegion()
        {
            if (cornerRadius <= 0 || Width < 2 || Height < 2) return;
            using var path = GlassMaterial.Rounded(new RectangleF(0, 0, Width, Height), Math.Min(cornerRadius, Math.Min(Width, Height) / 2f));
            Region = new Region(path);
        }
        protected override void WndProc(ref Message message)
        {
            if (Reservation is { } reservation && !IsDisposed)
            {
                if (message.Msg == AppBarReservation.Callback && message.WParam.ToInt32() == 1) BeginInvoke(new Action(reservation.Reposition));
                else if (message.Msg == AppBarReservation.Restart) BeginInvoke(new Action(reservation.Reconnect));
            }
            base.WndProc(ref message);
        }
        public void SetFrost(PixelBounds screen)
        {
            if (IsDisposed || Disposing || Width < 1 || Height < 1) return;
            _ = backdrop.RequestAsync(screen, new PixelBounds(Left, Top, Width, Height));
        }

        private void Render(Graphics graphics, Rectangle bounds)
        {
            if (bounds.Width <= 2 || bounds.Height <= 2) return;
            using var background = new SolidBrush(Color.FromArgb(36, 37, 42));
            graphics.FillRectangle(background, bounds);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var state = graphics.Save();
            try { paint(graphics, bounds, backdrop.Image); }
            catch (Exception error) when (PaintDiagnostics.IsRecoverable(error))
            {
                PaintDiagnostics.Record(Text, error);
                graphics.Restore(state);
                state = graphics.Save();
                graphics.FillRectangle(background, bounds);
                try { paint(graphics, bounds, null); }
                catch (Exception fallback) when (PaintDiagnostics.IsRecoverable(fallback))
                {
                    PaintDiagnostics.Record(Text + " fallback", fallback);
                    graphics.FillRectangle(background, bounds);
                }
            }
            finally { graphics.Restore(state); }
        }

        protected override void OnPaint(PaintEventArgs e) => Render(e.Graphics, ClientRectangle);

        public void RenderTo(string path)
        {
            using var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                if (Region is { } region) graphics.SetClip(region, CombineMode.Replace);
                Render(graphics, ClientRectangle);
            }
            bitmap.Save(path, ImageFormat.Png);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) backdrop.Dispose();
            base.Dispose(disposing);
        }
    }
}


