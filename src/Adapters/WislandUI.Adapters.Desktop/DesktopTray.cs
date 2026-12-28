namespace WislandUI.Adapters.Desktop;

public sealed class DesktopTray : IDisposable
{
    private readonly NotifyIcon icon;
    private readonly ContextMenuStrip menu;

    public DesktopTray(Action exit)
    {
        menu = new ContextMenuStrip();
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
