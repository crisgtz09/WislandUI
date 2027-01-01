using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

public sealed class DesktopTray : IDisposable
{
    private readonly NotifyIcon icon;
    private readonly ContextMenuStrip menu;

    private readonly ToolStripMenuItem faces = new("Reloj");
    private readonly ToolStripMenuItem monitors = new("Mover a pantalla");
    private readonly ToolStripMenuItem taskbar = new("Ocultar automáticamente la barra de Windows");
    private readonly ToolStripMenuItem clean = new("Modo limpio");
    private readonly ToolStripMenuItem status = new("Estado del sistema");
    private readonly ToolStripMenuItem statusToggle = new("Mostrar widget");
    private readonly ToolStripMenuItem statusMonitors = new("Mover a pantalla");
    private Func<DisplayInfo, Task>? moveStatus;
    private readonly Func<DisplayInfo, Task> move;

    public DesktopTray(Action exit, Action openGallery, Func<ClockFace, Task> select, Func<DisplayInfo, Task> move)
    {
        this.move = move;
        menu = new ContextMenuStrip();
        menu.Items.Add("Galería y edición…", null, (_, _) => openGallery());

        foreach (var (label, face) in new[] { ("Digital", ClockFace.Digital), ("Analógico", ClockFace.Analog), ("Vertical", ClockFace.Vertical) })
        {
            var option = new ToolStripMenuItem(label) { Checked = face == ClockFace.Digital };
            option.Click += async (_, _) =>
            {
                await select(face);
            };
            option.Tag = face;
            faces.DropDownItems.Add(option);
        }
        menu.Items.Add(faces);
        menu.Items.Add(monitors);
        menu.Items.Add("Salir de WislandUI", null, (_, _) => exit());
        icon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "WislandUI",
            ContextMenuStrip = menu,
            Visible = true
        };
    }

    public void EnableControlCenter(Action<int, int> open)
    {
        var item = new ToolStripMenuItem("Centro de control");
        Point invocation = Point.Empty;
        menu.Opening += (_, _) => invocation = Cursor.Position;
        item.Click += (_, _) => open(invocation.X, invocation.Y);
        menu.Items.Insert(0, item);
    }

    public void EnableOrganization(Action<int, int> open)
    {
        var item = new ToolStripMenuItem("Escritorio organizado");
        Point invocation = Point.Empty;
        menu.Opening += (_, _) => invocation = Cursor.Position;
        item.Click += (_, _) => open(invocation.X, invocation.Y);
        menu.Items.Insert(1, item);
    }

    public void EnableTaskbar(Action toggle, bool enabled, bool ownsChange)
    {
        taskbar.Click += (_, _) => toggle();
        SetTaskbar(enabled, ownsChange);
        menu.Items.Insert(2, taskbar);
    }

    public void SetTaskbar(bool enabled, bool ownsChange)
    {
        taskbar.Checked = enabled;
        taskbar.Enabled = !enabled || ownsChange;
        taskbar.Text = ownsChange ? "Restaurar barra de Windows" : enabled ? "Barra de Windows en ocultación automática" : "Ocultar automáticamente la barra de Windows";
    }

    public void EnableCleanMode(Action toggle)
    {
        clean.Click += (_, _) => toggle();
        menu.Items.Insert(2, clean);
    }

    public void SetCleanMode(bool enabled)
    {
        clean.Checked = enabled;
        clean.Text = enabled ? "Restaurar iconos del escritorio" : "Modo limpio (ocultar iconos)";
    }

    public void EnableAutomaticLayout(Func<Task> restore)
    {
        var item = new ToolStripMenuItem("Restaurar diseño automático");
        item.Click += async (_, _) =>
        {
            item.Enabled = false;
            try { await restore(); }
            finally { if (!item.IsDisposed) item.Enabled = true; }
        };
        menu.Items.Insert(2, item);
    }

    public void EnableStatus(Func<Task> toggle, Func<DisplayInfo, Task> move)
    {
        moveStatus = move;
        statusToggle.Click += async (_, _) =>
        {
            status.Enabled = false;
            try { await toggle(); }
            finally { if (!status.IsDisposed) status.Enabled = true; }
        };
        status.DropDownItems.Add(statusToggle);
        status.DropDownItems.Add(statusMonitors);
        menu.Items.Insert(2, status);
    }

    public void SetStatus(string? monitorId, IReadOnlyList<DisplayInfo> displays)
    {
        statusToggle.Checked = monitorId is not null;
        statusToggle.Text = monitorId is null ? "Mostrar widget" : "Ocultar widget";
        statusMonitors.Enabled = monitorId is not null;
        while (statusMonitors.DropDownItems.Count > 0)
        {
            var previous = statusMonitors.DropDownItems[0];
            statusMonitors.DropDownItems.RemoveAt(0);
            previous.Dispose();
        }
        foreach (var display in displays)
        {
            var entry = new ToolStripMenuItem(display.DeviceName.Split('\\').Last()) {
                Checked = monitorId == display.Id
            };
            entry.Click += async (_, _) =>
            {
                if (entry.Checked || moveStatus is null) return;
                status.Enabled = false;
                try { await moveStatus(display); }
                finally { if (!status.IsDisposed) status.Enabled = true; }
            };
            statusMonitors.DropDownItems.Add(entry);
        }
    }

    public void SetFace(ClockFace face)
    {
        foreach (ToolStripMenuItem item in faces.DropDownItems) item.Checked = Equals(item.Tag, face);
    }

    public void SetDisplays(IReadOnlyList<DisplayInfo> displays, string preferredId)
    {
        while (monitors.DropDownItems.Count > 0)
        {
            var previous = monitors.DropDownItems[0];
            monitors.DropDownItems.RemoveAt(0);
            previous.Dispose();
        }
        foreach (var display in displays)
        {
            var label = $"{display.DeviceName.Split('\\').Last()} · {display.Bounds.Width} × {display.Bounds.Height} · {display.Scale:P0}";
            if (display.IsPrimary) label += " (principal)";
            var item = new ToolStripMenuItem(label) { Checked = display.Id == preferredId };
            item.Click += async (_, _) =>
            {
                if (item.Checked) return;
                monitors.Enabled = false;
                try { await move(display); }
                finally { if (!monitors.IsDisposed) monitors.Enabled = true; }
            };
            monitors.DropDownItems.Add(item);
        }
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
    }

    public static void ShowStartupError(string message) =>
        MessageBox.Show(message, "WislandUI", MessageBoxButtons.OK, MessageBoxIcon.Error);
}

