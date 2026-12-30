namespace WislandUI.Domain.Desktop;

public sealed record SystemStatus(BatteryStatus? Battery, MemoryStatus? Memory);
