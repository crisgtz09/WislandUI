using WislandUI.Adapters.Desktop;
using WislandUI.Domain.Widgets;
namespace WislandUI.Host;
internal sealed record LiveWidgetOption(string Label, LiveWidgetKind Kind, WidgetDefinition Definition, int Width, int Height);
internal static class LiveWidgetOptions
{
    internal static readonly LiveWidgetOption[] All =
    [
        new("Batería", LiveWidgetKind.Battery, new("system.battery", 100, 100), 157, 157),
        new("Memoria", LiveWidgetKind.Memory, new("system.memory", 100, 100), 157, 157),
        new("Calendario", LiveWidgetKind.Calendar, new("calendar", 100, 100), 157, 157),
        new("Reproducción", LiveWidgetKind.Media, new("media.now", 220, 100), 328, 120)
    ];
}
