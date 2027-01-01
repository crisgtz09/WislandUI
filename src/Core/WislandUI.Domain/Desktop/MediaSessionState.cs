namespace WislandUI.Domain.Desktop;

public enum MediaCommand { Previous, TogglePlayback, Next }

public sealed record MediaSessionState(string Title, string Artist, bool Playing, bool CanPrevious, bool CanToggle, bool CanNext);
