namespace WislandUI.Domain.Desktop;

public sealed record MemoryStatus
{
    public MemoryStatus(ulong totalBytes, ulong availableBytes)
    {
        ArgumentOutOfRangeException.ThrowIfZero(totalBytes);
        if (availableBytes > totalBytes) throw new ArgumentOutOfRangeException(nameof(availableBytes));
        TotalBytes = totalBytes;
        AvailableBytes = availableBytes;
    }

    public ulong TotalBytes { get; }
    public ulong AvailableBytes { get; }
    public ulong UsedBytes => TotalBytes - AvailableBytes;
    public int Percentage => (int)Math.Round(100d * UsedBytes / TotalBytes);
}
