using WislandUI.Application.Ports.Outbound;

namespace WislandUI.Adapters.Windows.Desktop;

public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    private readonly TimeProvider timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public DateTimeOffset GetLocalTime() => timeProvider.GetLocalNow();
}
