using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WislandUI.Adapters.Windows.Desktop;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Host;

public sealed partial class ClockWidgetWindow : Window
{
    private readonly IDesktopInfo desktop;
    private readonly DispatcherQueueTimer timer;
    private int batteryTick;
    public bool IsClosed { get; private set; }

    public ClockWidgetWindow(IDesktopInfo desktop)
    {
        this.desktop = desktop ?? throw new ArgumentNullException(nameof(desktop));
        InitializeComponent();

        SystemBackdrop = new DesktopAcrylicBackdrop();
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
        }

        AppWindow.Resize(new SizeInt32(300, 172));

        timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += OnTick;
        Closed += OnClosed;

        UpdateClock();
        UpdateBattery();
        timer.Start();
    }

    public void ApplyPlacement(WidgetPlacement placement, IReadOnlyList<DisplayInfo> displays)
    {
        var display = displays.FirstOrDefault(item => item.Id == placement.MonitorId)
            ?? displays.FirstOrDefault(item => item.IsPrimary)
            ?? displays.FirstOrDefault();

        if (display is null)
        {
            ShowLayoutError();
            return;
        }

        var work = display.WorkArea;
        AppWindow.Move(new PointInt32(work.X, work.Y));

        double scale = WindowsWindowMetrics.GetScale(WinRT.Interop.WindowNative.GetWindowHandle(this));
        int width = (int)Math.Clamp(Math.Round(placement.Width * scale), 1d, work.Width);
        int height = (int)Math.Clamp(Math.Round(placement.Height * scale), 1d, work.Height);
        int x = (int)Math.Clamp(work.X + Math.Round(placement.X * scale), work.X, (long)work.X + work.Width - width);
        int y = (int)Math.Clamp(work.Y + Math.Round(placement.Y * scale), work.Y, (long)work.Y + work.Height - height);

        AppWindow.MoveAndResize(new RectInt32(x, y, width, height));
    }

    public void ShowLayoutError()
    {
        StatusText.Text = "Saved layout unavailable";
        StatusText.Visibility = Visibility.Visible;
    }

    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        UpdateClock();
        if (++batteryTick >= 30)
        {
            batteryTick = 0;
            UpdateBattery();
        }
    }

    private void UpdateClock()
    {
        var now = desktop.GetLocalTime();
        ClockText.Text = now.ToString("t", CultureInfo.CurrentCulture);
        DateText.Text = now.ToString("dddd, d MMM", CultureInfo.CurrentCulture);
    }

    private void UpdateBattery()
    {
        try
        {
            var status = desktop.GetBatteryStatus();
            if (status.IsPresent != true)
            {
                BatteryText.Visibility = Visibility.Collapsed;
                return;
            }

            BatteryText.Text = status.Percentage is int percentage
                ? $"Battery {percentage}%{(status.IsCharging == true ? " · Charging" : string.Empty)}"
                : "Battery level unavailable";
            BatteryText.Visibility = Visibility.Visible;
        }
        catch (Win32Exception)
        {
            BatteryText.Visibility = Visibility.Collapsed;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void OnClosed(object sender, WindowEventArgs e)
    {
        IsClosed = true;
        timer.Stop();
        timer.Tick -= OnTick;
    }
}
