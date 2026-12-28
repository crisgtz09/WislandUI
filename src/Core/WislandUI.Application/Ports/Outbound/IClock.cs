namespace WislandUI.Application.Ports.Outbound;

public interface IClock
{
    DateTimeOffset GetLocalTime();
}
