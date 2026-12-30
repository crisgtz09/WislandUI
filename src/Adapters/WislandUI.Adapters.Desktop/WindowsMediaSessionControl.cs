using System.Runtime.InteropServices;
using Windows.Media.Control;
using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Desktop;

public sealed class WindowsMediaSessionControl : IMediaSessionControl
{
    public async Task<MediaSessionState?> ReadAsync()
    {
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = manager.GetCurrentSession();
            if (session is null) return null;
            var media = await session.TryGetMediaPropertiesAsync();
            var playback = session.GetPlaybackInfo();
            if (media is null || playback is null || string.IsNullOrWhiteSpace(media.Title)) return null;
            var controls = playback.Controls;
            return new MediaSessionState(media.Title, media.Artist ?? "",
                playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                controls.IsPreviousEnabled, controls.IsPlayPauseToggleEnabled, controls.IsNextEnabled);
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    public async Task<bool> ExecuteAsync(MediaCommand command)
    {
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = manager.GetCurrentSession();
            if (session is null) return false;
            var controls = session.GetPlaybackInfo()?.Controls;
            if (controls is null) return false;
            return command switch
            {
                MediaCommand.Previous when controls.IsPreviousEnabled => await session.TrySkipPreviousAsync(),
                MediaCommand.TogglePlayback when controls.IsPlayPauseToggleEnabled => await session.TryTogglePlayPauseAsync(),
                MediaCommand.Next when controls.IsNextEnabled => await session.TrySkipNextAsync(),
                _ => false
            };
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            return false;
        }
    }
}
