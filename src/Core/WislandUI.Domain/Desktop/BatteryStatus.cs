namespace WislandUI.Domain.Desktop;

public sealed record BatteryStatus
{
    public BatteryStatus(bool? isPresent, bool? isConnectedToAc, bool? isCharging, int? percentage)
    {
        if (percentage is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(percentage));
        }

        if (isPresent == false && (isCharging == true || percentage.HasValue))
        {
            throw new ArgumentException("A device without a battery cannot report a battery charge.", nameof(isPresent));
        }

        IsPresent = isPresent;
        IsConnectedToAc = isConnectedToAc;
        IsCharging = isCharging;
        Percentage = percentage;
    }

    public bool? IsPresent { get; }
    public bool? IsConnectedToAc { get; }
    public bool? IsCharging { get; }
    public int? Percentage { get; }
}
