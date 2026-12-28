namespace WislandUI.Domain.Widgets;

public sealed record WidgetInstance
{
    public WidgetInstance(Guid id, string definitionKey, WidgetPlacement placement)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A widget must have a non-empty identifier.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(definitionKey);
        ArgumentNullException.ThrowIfNull(placement);

        Id = id;
        DefinitionKey = definitionKey;
        Placement = placement;
    }

    public Guid Id { get; }
    public string DefinitionKey { get; }
    public WidgetPlacement Placement { get; }

    public WidgetInstance Relocate(WidgetPlacement placement)
        => new(Id, DefinitionKey, placement);
}
