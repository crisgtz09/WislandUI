namespace WislandUI.Application.Ports.Outbound;

public interface ICleanDesktopSession : IDisposable
{
    bool Enabled { get; }
    bool TryEnable();
    bool TryDisable();
    void Refresh();
}
