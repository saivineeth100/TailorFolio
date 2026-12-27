using System.Collections.Immutable;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.ResumeEngine.Documents;

public static class DocumentResolver
{
    /// <summary>Builds both previews from the saved inputs. Diagnostics and source mappings stay in the owner envelope.</summary>
    public static PreviewResult Preview(DocumentSnapshot snapshot,
        ImmutableHashSet<DraftFieldId>? approvedManual = null)
    {
        var (design, issue) = Resolve(snapshot);
        if (design is null) return new(null, issue);
        var owner = new DocumentProjection(snapshot, design, DocumentAudience.Owner);
        var recipient = new DocumentProjection(snapshot, design, DocumentAudience.Recipient, approvedManual);
        return new(new(owner.Build(), recipient.Build(), [.. owner.References], [.. recipient.References],
            [.. owner.Diagnostics.Concat(recipient.Diagnostics).Distinct()]), null);
    }

    /// <summary>Builds an owner-only document without the editing and delivery inventories.</summary>
    public static DocumentContent? ResolveOwner(DocumentSnapshot snapshot)
    {
        var (design, _) = Resolve(snapshot);
        return design is null ? null : new DocumentProjection(snapshot, design, DocumentAudience.Owner).Build();
    }

    /// <summary>Builds recipient content with any separately approved manual-only fields supplied by the trusted host.</summary>
    public static DocumentContent? ResolveRecipient(DocumentSnapshot snapshot, ImmutableHashSet<DraftFieldId> approvedManual)
    {
        var (design, _) = Resolve(snapshot);
        return design is null ? null : new DocumentProjection(snapshot, design, DocumentAudience.Recipient, approvedManual).Build();
    }

    /// <summary>Builds a fresh delegated view using the host's current field allowlist.</summary>
    public static AssistantDocument? ResolveAssistant(DocumentSnapshot snapshot, ImmutableHashSet<DraftFieldId> permitted)
    {
        var (design, _) = Resolve(snapshot);
        if (design is null) return null;
        var projection = new DocumentProjection(snapshot, design, DocumentAudience.Assistant, permitted);
        return new(projection.Build(), projection.Partial);
    }

    private static DesignResult Resolve(DocumentSnapshot snapshot)
    {
        var seen = new HashSet<DraftFieldId>();
        foreach (var field in snapshot.Fields)
        {
            var target = field.Target;
            if (!seen.Add(target) || target.Item.Draft != snapshot.Tree.Draft ||
                !snapshot.Design.Items.TryGetValue(target.Item, out var selection) || !selection.Fields.Contains(target.Key) ||
                (field.Binding is { } binding ? binding.Target != target || selection.Kind is null : selection.Kind is not null))
                return new(null, new("SOURCE_KEY_MISMATCH", "Use one accepted source for each selected draft field."));
        }
        var result = DesignResolver.Resolve(snapshot.Tree, snapshot.Design);
        if (result.Design is not { } resolved) return result;
        var captions = new HashSet<(PlacementId, FieldKey)>();
        foreach (var caption in snapshot.Captions)
        {
            if (!captions.Add((caption.Placement, caption.Field)) ||
                !resolved.Tree.Placements.TryGetValue(caption.Placement, out var node) ||
                resolved.Tree.Nodes[node].Item is not { } item || !snapshot.Design.Items[item].Fields.Contains(caption.Field))
                return new(null, new("INVALID_CAPTION", "Choose a selected field on this placement."));
        }
        return result;
    }
}

internal enum DocumentAudience { Owner, Recipient, Assistant }
