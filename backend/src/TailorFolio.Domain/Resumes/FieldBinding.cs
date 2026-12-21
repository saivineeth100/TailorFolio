namespace TailorFolio.Domain.Resumes;

public sealed record FieldBinding
{
    public DraftFieldId Target { get; }
    public SourceVersion Source { get; }

    /// <summary>
    /// Derives the source key from the draft field. The caller supplies the selected item's
    /// authorized master record and accepted version, never a proposed rewrite's references.
    /// </summary>
    public FieldBinding(DraftFieldId target, MasterRecordId selectedRecord, int acceptedVersion)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(selectedRecord);
        if (target.Item.Draft.Workspace != selectedRecord.Workspace)
        {
            throw new ArgumentException("The selected record must belong to the draft workspace.", nameof(selectedRecord));
        }

        Target = target;
        Source = new SourceVersion(new MasterFieldId(selectedRecord, target.Key), acceptedVersion);
    }

    public FieldBinding CopyTo(DraftItemId newItem)
    {
        ArgumentNullException.ThrowIfNull(newItem);
        if (newItem.Draft == Target.Item.Draft)
        {
            throw new ArgumentException("A fork requires a different draft.", nameof(newItem));
        }

        return new FieldBinding(new DraftFieldId(newItem, Target.Key), Source.Field.Record, Source.Version);
    }
}
