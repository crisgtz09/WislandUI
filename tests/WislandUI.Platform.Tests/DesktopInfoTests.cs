using WislandUI.Adapters.Windows.Desktop;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Application.UseCases;
using WislandUI.Domain.Desktop;

namespace WislandUI.Platform.Tests;

public sealed class DesktopInfoTests
{
    [Fact]
    public void ChargingBatteryReportsRealPercentage()
    {
        var status = WindowsBatteryStatusReader.MapStatus(1, 8, 74);

        Assert.True(status.IsPresent);
        Assert.True(status.IsConnectedToAc);
        Assert.True(status.IsCharging);
        Assert.Equal(74, status.Percentage);
    }

    [Fact]
    public void DesktopWithoutBatteryDoesNotReportZeroPercent()
    {
        var status = WindowsBatteryStatusReader.MapStatus(1, 128, 255);

        Assert.False(status.IsPresent);
        Assert.Null(status.Percentage);
        Assert.False(status.IsCharging);
    }

    [Fact]
    public void UnknownPowerStatusPreservesUnknownValues()
    {
        var status = WindowsBatteryStatusReader.MapStatus(255, 255, 255);

        Assert.Null(status.IsPresent);
        Assert.Null(status.IsConnectedToAc);
        Assert.Null(status.IsCharging);
        Assert.Null(status.Percentage);
    }

    [Fact]
    public void PresentBatteryMayHaveUnknownPercentage()
    {
        var status = WindowsBatteryStatusReader.MapStatus(0, 1, 255);

        Assert.True(status.IsPresent);
        Assert.False(status.IsConnectedToAc);
        Assert.Null(status.Percentage);
    }

    [Fact]
    public void SystemClockReadsInjectedTimeProvider()
    {
        var now = new DateTimeOffset(2026, 1, 10, 12, 30, 0, TimeSpan.Zero);
        var clock = new SystemClock(new FixedTimeProvider(now));

        Assert.Equal(now, clock.GetLocalTime());
    }

    [Fact]
    public void DesktopInfoUsesPortsRatherThanPlatformApis()
    {
        var now = new DateTimeOffset(2026, 1, 10, 12, 30, 0, TimeSpan.Zero);
        var status = new BatteryStatus(true, false, false, 60);
        var display = new DisplayInfo("display-2",
            new PixelBounds(-1920, 0, 1920, 1080), new PixelBounds(-1920, 0, 1920, 1040), false);
        var service = new DesktopInfoService(new SystemClock(new FixedTimeProvider(now)),
            new FixedBattery(status), new FixedDisplays(display));

        Assert.Equal(now, service.GetLocalTime());
        Assert.Equal(status, service.GetBatteryStatus());
        Assert.Equal(display, Assert.Single(service.GetDisplays()));
    }

    [Fact]
    public void UnsupportedPlatformsFailExplicitly()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Throws<PlatformNotSupportedException>(() => new WindowsBatteryStatusReader().GetStatus());
            Assert.Throws<PlatformNotSupportedException>(() => new WindowsDisplayTopology().GetDisplays());
        }
    }

    [Fact]
    public void BatteryStatusRejectsInvalidCharge()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BatteryStatus(true, false, false, 101));
    }

    private sealed class FixedTimeProvider(DateTimeOffset current) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => current;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class FixedBattery(BatteryStatus status) : IBatteryStatusReader
    {
        public BatteryStatus GetStatus() => status;
    }

    private sealed class FixedDisplays(DisplayInfo display) : IDisplayTopology
    {
        public IReadOnlyList<DisplayInfo> GetDisplays() => [display];
    }
}
