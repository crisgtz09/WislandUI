using WislandUI.Adapters.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Host;

internal sealed record ClockOption(string Label, ClockFace Face, WidgetDefinition Definition, int Width, int Height);

internal static class ClockOptions
{
    internal static readonly ClockOption[] All =
    [
        new("Digital", ClockFace.Digital, new("clock", 220, 100), 328, 120),
        new("Analógico", ClockFace.Analog, new("clock.analog", 100, 100), 157, 157),
        new("Vertical", ClockFace.Vertical, new("clock.vertical", 100, 100), 157, 157)
    ];

    internal static ClockOption For(ClockFace face) => All.First(option => option.Face == face);
    internal static ClockFace FromKey(string key) => All.First(option => option.Definition.Key == key).Face;
}
