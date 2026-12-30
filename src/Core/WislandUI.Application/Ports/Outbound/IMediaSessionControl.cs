using WislandUI.Domain.Desktop;

namespace WislandUI.Application.Ports.Outbound;

public interface IMediaSessionControl
{
    Task<MediaSessionState?> ReadAsync();
    Task<bool> ExecuteAsync(MediaCommand command);
}
