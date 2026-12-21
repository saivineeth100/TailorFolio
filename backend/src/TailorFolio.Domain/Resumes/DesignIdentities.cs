namespace TailorFolio.Domain.Resumes;

public sealed record NodeId(DraftId Draft, string Value)
{
    public DraftId Draft { get; } = Draft ?? throw new ArgumentNullException(nameof(Draft));
    public string Value { get; } = Identity.Required(Value);
}

public sealed record PlacementId(DraftId Draft, string Value)
{
    public DraftId Draft { get; } = Draft ?? throw new ArgumentNullException(nameof(Draft));
    public string Value { get; } = Identity.Required(Value);
}

/// <summary>Identifies a logical link within one placement, independent of its label or destination.</summary>
public sealed record LinkSlotId(PlacementId Placement, string Key)
{
    public PlacementId Placement { get; } = Placement ?? throw new ArgumentNullException(nameof(Placement));
    public string Key { get; } = Identity.Required(Key);
}
