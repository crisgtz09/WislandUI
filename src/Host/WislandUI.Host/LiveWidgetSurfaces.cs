using System.ComponentModel;
using WislandUI.Adapters.Desktop;
using WislandUI.Application.Ports.Inbound;
using WislandUI.Domain.Desktop;
using WislandUI.Domain.Widgets;

namespace WislandUI.Host;

internal sealed class LiveWidgetSurfaces
{
    private readonly Dictionary<Guid, LiveDesktopWidget> surfaces = [];
    private readonly HashSet<Guid> unavailable = [];

    public void Refresh(IReadOnlyList<WidgetInstance> widgets, IReadOnlyList<DisplayInfo> displays,
        ISystemStatus status, Func<MediaSessionState?> media, bool cleanDesktop, Action<string> log)
    {
        foreach (var widget in widgets)
        {
            try
            {
                if (!surfaces.TryGetValue(widget.Id, out var surface))
                {
                    var option = LiveWidgetOptions.All.First(x => x.Definition.Key == widget.DefinitionKey);
                    surface = new LiveDesktopWidget(option.Kind, status, media, widget.Placement, displays, cleanDesktop);
                    surfaces.Add(widget.Id, surface);
                }
                surface.Refresh();
                if (unavailable.Remove(widget.Id)) log($"Restored {widget.DefinitionKey} ({widget.Id}).");
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception)
            {
                if (surfaces.Remove(widget.Id, out var lost)) lost.Dispose();
                if (unavailable.Add(widget.Id)) log($"Lost {widget.DefinitionKey} ({widget.Id}): {error}");
            }
        }
    }

    public void Clear()
    {
        foreach (var surface in surfaces.Values) surface.Dispose();
        surfaces.Clear();
        unavailable.Clear();
    }
}
