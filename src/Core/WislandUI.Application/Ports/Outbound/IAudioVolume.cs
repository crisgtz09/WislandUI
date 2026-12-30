namespace WislandUI.Application.Ports.Outbound;

public interface IAudioVolume
{
    int? Read();
    int? Write(int percentage);
}
