using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Designs;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore
{
    internal async Task<DraftResult> StageArrangementAsync(Owner owner, Guid id, ArrangeDelegatedDraft request,
        IReadOnlySet<Guid> locked, CancellationToken token)
    {
        DetachSavedDraft(owner.Workspace, id);
        var draft = await Drafts(owner).AsTracking().SingleOrDefaultAsync(row => row.Id == id, token);
        if (draft is null) return new(null, "NOT_FOUND");
        if (draft.Version != request.ExpectedVersion) return new(null, "VERSION_MISMATCH");

        var version = draft.Version + 1;
        var saveDesign = request.Component is not null || (draft.DesignVersion.HasValue && request.ItemOrder is not null);
        if (saveDesign)
        {
            var document = await ArrangementDesignAsync(owner, draft, request.ItemOrder, token);
            var entries = document.Nodes.ToDictionary(node => node.Id);
            var lockedCaptions = document.Captions.Where(caption => caption.Locked).Select(caption => caption.Placement).ToHashSet();
            // A placement can carry nested content whose locks must survive the edit.
            bool IsLocked(DesignEntry node) =>
                (node.Item is { } item && locked.Contains(item)) ||
                (node.Placement is { } placement && lockedCaptions.Contains(placement)) ||
                node.Children.Any(child => IsLocked(entries[child.Node]));

            if (draft.DesignVersion.HasValue && request.ItemOrder is { } order)
            {
                if (ReorderDesign(document, order, IsLocked) is not { } arranged) return new(null, "REVIEW_REQUIRED");
                document = arranged;
            }
            if (request.Component is { } component)
            {
                var result = ReplaceComponent(document, component, IsLocked);
                if (result.Document is not { } replacement) return new(null, result.Error);
                document = replacement;
            }

            if (document.ToTree(new(owner.Workspace.ToString(), id.ToString())) is not { } tree)
                return new(null, "INVALID_DESIGN");
            var staged = await StageDesignAsync(owner, draft, document, tree, token);
            if (staged.Saved is null) return new(null, staged.Error);
        }

        var error = await EditFieldsAsync(owner, id, [], request.ItemOrder, token);
        if (error is not null) return new(null, error);
        if (!saveDesign)
            db.Entry(draft).CurrentValues.SetValues(draft with { Version = version });
        return new(new(id, version), null);
    }

    private static (DraftDesignDocument? Document, string? Error) ReplaceComponent(
        DraftDesignDocument document, PlaceDraftComponent component, Func<DesignEntry, bool> isLocked)
    {
        var matches = document.Nodes.Where(node => node.Item == component.Item && node.Placement is not null &&
                (component.Placement is null || node.Placement == component.Placement)).ToArray();
        if (matches is not [var selected]) return (null, "PLACEMENT_REQUIRED");
        if (isLocked(selected)) return (null, "REVIEW_REQUIRED");
        var nodes = document.Nodes.Select(node => node.Id == selected.Id
            ? node with { Component = component.Component, ComponentVersion = component.Version }
            : node);
        return (document with { Nodes = [.. nodes] }, null);
    }

    private static DraftDesignDocument? ReorderDesign(DraftDesignDocument document, Guid[] order, Func<DesignEntry, bool> isLocked)
    {
        var ranks = order.Select((item, index) => (item, index)).ToDictionary(entry => entry.item, entry => entry.index);
        var placements = document.Nodes.Where(node => node.Item.HasValue).ToDictionary(node => node.Id);
        var nodes = new List<DesignEntry>(document.Nodes.Length);
        foreach (var parent in document.Nodes)
        {
            var children = parent.Children.ToArray();
            // Reorder sibling placements within their existing named slot. Keep containers in place.
            var slots = parent.Children.Select((child, index) => (child, index))
                .Where(entry => placements.TryGetValue(entry.child.Node, out var node) && ranks.ContainsKey(node.Item!.Value))
                .GroupBy(entry => entry.child.Slot);
            foreach (var slot in slots)
            {
                var ordered = slot.OrderBy(entry => ranks[placements[entry.child.Node].Item!.Value]).ToArray();
                foreach (var (original, next) in slot.Zip(ordered))
                {
                    if (original.child != next.child && isLocked(placements[original.child.Node]))
                        return null;
                    children[original.index] = next.child;
                }
            }
            nodes.Add(parent with { Children = children });
        }
        return document with { Nodes = [.. nodes] };
    }

    internal async Task<(DelegatedDesign? Design, string? Issue)> InspectArrangementAsync(
        Owner owner, Guid id, CancellationToken token)
    {
        var draft = await Drafts(owner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (draft is null) return (null, "NOT_FOUND");
        var document = await ArrangementDesignAsync(owner, draft, null, token);
        if (document.ToTree(new(owner.Workspace.ToString(), id.ToString())) is not { } tree)
            return (null, "INVALID_DESIGN");
        var (inputs, _) = await DesignInputsAsync(owner, id, tree, token);
        var resolved = DesignResolver.Resolve(tree, inputs);
        if (resolved.Design is not { Tree: var validated }) return (null, resolved.Issue?.Code ?? "INVALID_DESIGN");

        var active = validated.ActiveOrder.ToHashSet();
        DelegatedPlacement[] placements = draft.DesignVersion is null ? [] : [.. validated.ActiveOrder
            .Concat(validated.Placements.Values.Where(node => !active.Contains(node)).OrderBy(node => node.Value, StringComparer.Ordinal))
            .Select(id => (Node: validated.Nodes[id], Active: active.Contains(id)))
            .Where(entry => entry.Node.Placement is not null && entry.Node.Item is not null)
            .Select(entry => new DelegatedPlacement(Guid.Parse(entry.Node.Item!.Value),
                entry.Node.Placement!.Value, entry.Node.Component.Id, entry.Node.Component.Version, entry.Active))];
        return (new(new(id, draft.Version), draft.DesignVersion ?? 0, placements), null);
    }

    private async Task<DraftDesignDocument> ArrangementDesignAsync(Owner owner, DraftRow draft, Guid[]? order,
        CancellationToken token)
    {
        if (draft.DesignVersion is { } version)
            return ReadDocument(await Designs(owner, draft.Id).SingleAsync(row => row.Version == version, token));

        var id = new DraftId(owner.Workspace.ToString(), draft.Id.ToString());
        var blank = InitialDesign(id, [], new()).ToTree(id)!;
        var (inputs, _) = await DesignInputsAsync(owner, draft.Id, blank, token);
        return InitialDesign(id, order ?? await OrderedDraftItemsAsync(owner, draft.Id, token), inputs);
    }
}
