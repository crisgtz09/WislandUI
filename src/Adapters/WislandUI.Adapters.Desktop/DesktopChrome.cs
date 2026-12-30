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
    private bool? wasVisible;

    public DesktopChrome(DisplayInfo display, IDesktopInfo desktop, Action<int, int> openControls, Action openGallery, Action<int, int> openOrganizer, Action toggleMedia)
    {
        this.display = display;
        this.desktop = desktop;
        this.openControls = openControls;
        this.openGallery = openGallery;
        this.openOrganizer = openOrganizer;
        this.toggleMedia = toggleMedia;
        apps = DiscoverApps();
        var work = display.WorkArea;
        int pad = Px(10);
        int barWidth = Math.Max(1, work.Width - 2 * pad);
        int barHeight = Px(38);
        bar = new ChromeWindow(new Rectangle(work.X + pad, work.Y + pad, barWidth, barHeight),
            Px(17), "WislandUI - Barra superior", DrawBar, BarClick);
        int dockWidth = Math.Min(barWidth, Px(24 + apps.Count * 60));
        int dockHeight = Px(70);
        dock = new ChromeWindow(new Rectangle(work.X + (work.Width - dockWidth) / 2,
            work.Y + Math.Max(0, work.Height - dockHeight - pad), dockWidth, dockHeight),
            Px(24), "WislandUI - Dock", DrawDock, DockClick);
        dock.MouseMove += (_, eventArgs) => SetDockHover(DockIndex(eventArgs.Location));
        dock.MouseLeave += (_, _) => SetDockHover(-1);
        RefreshRunning();
        bar.SetFrost(display.Bounds);
        dock.SetFrost(display.Bounds);
    }

    private int Px(double value) => Math.Max(1, (int)Math.Round(value * display.Scale));
    private GlassMaterial Material(Bitmap? frost) => new(theme.GetColorValue(UIColorType.Background).G > 127,
        frost is null ? (byte)226 : (byte)104);

    public void Refresh()
    {
        bool visible = IsDesktopForeground();
        if (visible != wasVisible)
        {
            if (visible) { bar.Show(); dock.Show(); }
            else { bar.Hide(); dock.Hide(); }
            wasVisible = visible;
        }
        if (visible && ++runningTicks >= 5) { runningTicks = 0; RefreshRunning(); }
        if (visible && ++ticks >= 2)
        {
            ticks = 0;
            bar.Invalidate();
            dock.Invalidate();
        }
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
        PaintGlass(g, area, Px(16), material, frost);
        using var ink = new SolidBrush(material.Ink);
        using var font = new Font("Segoe UI Semibold", Px(13), GraphicsUnit.Pixel);
        using var detail = new Font("Segoe UI", Px(12), GraphicsUnit.Pixel);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        using var left = new StringFormat { LineAlignment = StringAlignment.Center };
        if (area.Width > Px(420))
        {
            g.DrawString("WislandUI", font, ink, new RectangleF(Px(16), 0, Px(95), area.Height), left);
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
        g.DrawString(status, font, ink, new RectangleF(Math.Max(0, area.Width - Px(290)), 0,
            Math.Min(area.Width, Px(156)), area.Height), right);
        using var highlight = new SolidBrush(Color.FromArgb(28, material.Ink));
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
        else if (point.X < Px(205)) openGallery();
        else if (bar.ClientSize.Width > Px(650) && point.X < Px(305)) openOrganizer(display.Bounds.X, display.Bounds.Y);
        else if (media?.CanToggle == true && bar.ClientSize.Width > Px(920) &&
            Math.Abs(point.X - bar.ClientSize.Width / 2f) <= Px(125)) toggleMedia();
    }

    private void DrawDock(Graphics g, Rectangle area, Bitmap? frost)
    {
        var material = Material(frost);
        PaintGlass(g, area, Px(23), material, frost);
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
            g.DrawIcon(item.Icon, new Rectangle(x, y, size, size));
            if (item.Window != IntPtr.Zero)
            {
                using var indicator = new SolidBrush(material.Ink);
                g.FillEllipse(indicator, mid - Px(2), area.Height - Px(8), Px(4), Px(4));
            }
        }
    }

    private int DockIndex(Point point)
    {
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
        foreach (var item in apps)
        {
            item.Window = IntPtr.Zero;
            if (string.IsNullOrEmpty(item.ProcessName)) continue;
            try
            {
                foreach (var process in Process.GetProcessesByName(item.ProcessName))
                {
                    using (process)
                    {
                        if (item.Window != IntPtr.Zero) continue;
                        try
                        {
                            var handle = process.MainWindowHandle;
                            if (handle == IntPtr.Zero || !IsWindowVisible(handle)) continue;
                            if (item.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                            {
                                var kind = new StringBuilder(128);
                                GetClassName(handle, kind, kind.Capacity);
                                if (kind.ToString() != "CabinetWClass") continue;
                            }
                            item.Window = handle;
                        }
                        catch (InvalidOperationException) { }
                        catch (System.ComponentModel.Win32Exception) { }
                    }
                }
            }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }

    private void DockClick(Point point)
    {
        int index = DockIndex(point);
        if (index < 0) return;
        var item = apps[index];
        RefreshRunning();
        if (item.Window != IntPtr.Zero && IsWindowVisible(item.Window))
        {
            if (IsIconic(item.Window)) ShowWindowAsync(item.Window, 9);
            if (SetForegroundWindow(item.Window)) return;
        }
        try { Process.Start(new ProcessStartInfo(item.Target) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { }
        catch (InvalidOperationException) { }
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
            entries.Add(new DockEntry(shortcut, label, processName, ReadIcon(target ?? shortcut)));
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

    internal static Icon ReadIcon(string path)
    {
        var result = SHGetFileInfo(path, 0, out var info, (uint)Marshal.SizeOf<ShellFileInfo>(), 0x100);
        if (result != IntPtr.Zero && info.Icon != IntPtr.Zero)
        {
            try { return (Icon)Icon.FromHandle(info.Icon).Clone(); }
            finally { DestroyIcon(info.Icon); }
        }
        return (Icon)SystemIcons.Application.Clone();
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
        bar.Dispose();
        dockTip.Dispose();
        dock.Dispose();
        foreach (var app in apps) app.Icon.Dispose();
    }

    private sealed record DockEntry(string Target, string Label, string? ProcessName, Icon Icon)
    {
        public IntPtr Window { get; set; }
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
        private Bitmap? frost;

        public ChromeWindow(Rectangle bounds, int radius, string title, Action<Graphics, Rectangle, Bitmap?> paint, Action<Point> click)
        {
            this.paint = paint;
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Bounds = bounds;
            using var region = GlassMaterial.Rounded(new RectangleF(0, 0, bounds.Width, bounds.Height),
                Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f));
            Region = new Region(region);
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

        public void SetFrost(PixelBounds screen)
        {
            frost = WallpaperFrost.Load(screen, new PixelBounds(Left, Top, Width, Height));
        }

        private void Render(Graphics graphics, Rectangle bounds)
        {
            using var background = new SolidBrush(Color.FromArgb(36, 37, 42));
            graphics.FillRectangle(background, bounds);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            paint(graphics, bounds, frost);
        }

        protected override void OnPaint(PaintEventArgs e) => Render(e.Graphics, ClientRectangle);

        public void RenderTo(string path)
        {
            using var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SetClip(Region! , CombineMode.Replace);
                Render(graphics, ClientRectangle);
            }
            bitmap.Save(path, ImageFormat.Png);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) frost?.Dispose();
            base.Dispose(disposing);
        }
    }
}
