namespace WislandUI.Adapters.Desktop;

public sealed class DesktopTray : IDisposable
{
    private readonly NotifyIcon icon;
    private readonly ContextMenuStrip menu;

    public DesktopTray(Action exit, Action<ClockFace> select)
    {
        menu = new ContextMenuStrip();
        var faces = new ToolStripMenuItem("Reloj");
        foreach (var (label, face) in new[] { ("Digital", ClockFace.Digital), ("Analógico", ClockFace.Analog), ("Vertical", ClockFace.Vertical) })
        {
            var option = new ToolStripMenuItem(label) { Checked = face == ClockFace.Digital };
            option.Click += (_, _) =>
            {
                select(face);
                foreach (ToolStripMenuItem item in faces.DropDownItems) item.Checked = item == option;
            };
            faces.DropDownItems.Add(option);
        }
        menu.Items.Add(faces);
        menu.Items.Add("Salir de WislandUI", null, (_, _) => exit());
        icon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "WislandUI",
            ContextMenuStrip = menu,
            Visible = true
        };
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
