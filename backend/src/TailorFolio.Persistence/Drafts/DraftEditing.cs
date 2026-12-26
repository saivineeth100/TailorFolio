using TailorFolio.Application.Drafts;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Profiles;
using TailorFolio.Persistence.Operations;
using TailorFolio.Persistence.Profiles;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore
{
    private const int MaxCommands = 100;
    private const string EditOperation = "edit-draft";

    private sealed record CurrentField(int Version, string Value, string? Label, bool AllowsWording);

    private async Task<Dictionary<(Guid Record, string Key), CurrentField>> LatestFieldsAsync(
        Owner owner, Guid[] ids, CancellationToken token)
    {
        if (ids.Length == 0) return [];
        var fields = from field in EligibleFields(LatestVersions(owner, ids))
                     join record in db.Set<ProfileRecord>() on new { field.WorkspaceId, field.Id }
                         equals new { record.WorkspaceId, record.Id }
                     select new { field.Id, field.Key, field.Version, field.Value, field.Label, record.Kind, field.Descriptive };
        return await fields.ToDictionaryAsync(f => (f.Id, f.Key),
            f => new CurrentField(f.Version, f.Value, f.Label, ProfileRules.AllowsDraftWording(f.Kind, f.Key, f.Descriptive)), token);
    }

    public async Task<DraftResult> EditAsync(Owner owner, Guid id, EditDraft request, CancellationToken token)
    {
        if (request.RequestId == Guid.Empty || request.ExpectedVersion is <= 0 or int.MaxValue ||
            request.Commands is not { Length: <= MaxCommands } ||
            (request.Commands.Length == 0 && request.Preferences is null && request.ItemOrder is null) ||
            request.Commands.Any(c => !Valid(c)) || request.ItemOrder is { Length: > MaxFields })
            return new(null, "INVALID_DRAFT");

        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return new(null, "NOT_FOUND");
        var fingerprint = Fingerprint(new { id, request });
        var prior = await db.Receipts.AsNoTracking().SingleOrDefaultAsync(r => r.WorkspaceId == owner.Workspace &&
            r.Actor == owner.Actor && r.Client == owner.Client && r.Operation == EditOperation && r.Key == request.RequestId, token);
        if (prior != null) return prior.Fingerprint == fingerprint
            ? new(new(id, checked((int)prior.Version)), null)
            : new(null, "KEY_REUSED");

        DetachSavedDraft(owner.Workspace, id);
        var draft = await Drafts(owner).AsTracking().SingleOrDefaultAsync(d => d.Id == id, token);
        if (draft is null) return new(null, "NOT_FOUND");
        if (draft.Version != request.ExpectedVersion) return new(null, "VERSION_MISMATCH");
        var next = draft with { Version = draft.Version + 1 };
        if (request.Preferences is { } preferences)
        {
            if (!await ValidPreferencesAsync(owner, preferences, token)) return new(null, "INVALID_PREFERENCES");
            next = next with { Pinned = preferences.Pinned.ToArray(), Preferred = preferences.Preferred.ToArray(), Excluded = preferences.Excluded.ToArray() };
        }

        var error = await EditFieldsAsync(owner, id, request.Commands, request.ItemOrder, token);
        if (error != null) return new(null, error);
        db.Entry(draft).CurrentValues.SetValues(next);
        db.Receipts.Add(new(owner.Workspace, Guid.NewGuid(), owner.Actor, owner.Client, EditOperation,
            request.RequestId, fingerprint, next.Version, clock.GetUtcNow()));
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return Saved(next);
    }

    private void DetachSavedDraft(Guid workspace, Guid id)
    {
        // A tracking query reuses cached objects even after another connection commits.
        // Refresh the draft and its fields together under the owner lock, leaving unrelated state alone.
        var cached = db.ChangeTracker.Entries()
            .Where(entry => entry.State == EntityState.Unchanged)
            .Where(entry => entry.Entity switch
            {
                DraftRow draft => draft.WorkspaceId == workspace && draft.Id == id,
                DraftFieldRow field => field.WorkspaceId == workspace && field.DraftId == id,
                _ => false
            }).ToArray();
        foreach (var entry in cached) entry.State = EntityState.Detached;
    }

    private static bool Valid(DraftCommand? command)
    {
        if (command is null || command.Item == Guid.Empty || !Text(command.Key, MaxKeyLength)) return false;
        return command switch
        {
            { Action: "replace", Option: null, SourceVersion: null } => Text(command.Text, MaxTextLength),
            { Action: "adopt-source", Option: null, Text: null, SourceVersion: > 0 } => true,
            { Action: "keep-local", Option: null, SourceVersion: > 0 } => Text(command.Text, MaxTextLength),
            { Action: "save-option", Option: Guid option, SourceVersion: null } =>
                option != Guid.Empty && Text(command.Text, MaxTitleLength),
            { Action: "apply-option", Option: Guid option, Text: null, SourceVersion: null } => option != Guid.Empty,
            { Action: "reset" or "hide" or "show" or "lock" or "unlock", Option: null, Text: null, SourceVersion: null } => true,
            _ => false
        };
    }

    private async Task<bool> ValidPreferencesAsync(Owner owner, DraftPreferences preferences, CancellationToken token)
    {
        static bool ValidSet(Guid[]? ids) => ids is { Length: <= MaxFields } && !ids.Contains(Guid.Empty) &&
            ids.Distinct().Count() == ids.Length;
        if (!ValidSet(preferences.Pinned) || !ValidSet(preferences.Preferred) || !ValidSet(preferences.Excluded)) return false;
        var ids = preferences.Pinned.Union(preferences.Preferred).Union(preferences.Excluded).ToArray();
        return ids.Length == 0 || await db.Set<ProfileRecord>().CountAsync(r =>
            r.WorkspaceId == owner.Workspace && ids.Contains(r.Id), token) == ids.Length;
    }

    private async Task<string?> EditFieldsAsync(Owner owner, Guid draft, DraftCommand[] commands, Guid[]? order, CancellationToken token)
    {
        if (commands.Length == 0 && order is null) return null;
        var items = commands.Select(c => c.Item).Distinct().ToArray();
        var selected = Fields(owner, draft);
        var fields = await (order is null ? selected.Where(f => items.Contains(f.Item)) : selected)
            .AsTracking().ToDictionaryAsync(f => (f.Item, f.Key), token);
        if (order != null && (order.Distinct().Count() != order.Length || !order.ToHashSet().SetEquals(fields.Keys.Select(key => key.Item))))
            return "INVALID_DRAFT";
        var pending = new Dictionary<(Guid, string), DraftFieldRow>(fields);
        var commanded = items.ToHashSet();
        var records = fields.Values.Where(f => commanded.Contains(f.Item) && f.SourceRecord.HasValue)
            .Select(f => f.SourceRecord!.Value).Distinct().ToArray();
        var latest = await LatestFieldsAsync(owner, records, token);
        var optionIds = commands.Where(c => c.Option.HasValue).Select(c => c.Option!.Value).Distinct().ToArray();
        var options = optionIds.Length == 0 ? [] : await db.Set<WordingOptionRow>().AsNoTracking()
            .Where(o => o.WorkspaceId == owner.Workspace && optionIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, token);
        var added = new List<WordingOptionRow>();

        foreach (var command in commands)
        {
            token.ThrowIfCancellationRequested();
            var key = (command.Item, command.Key);
            if (!pending.TryGetValue(key, out var field)) return "NOT_FOUND";
            var source = field.SourceRecord is Guid record ? latest.GetValueOrDefault((record, field.Key)) : null;
            var (updated, error) = Apply(field, command, source, options, added);
            if (error != null) return error;
            pending[key] = updated;
        }

        if (order != null)
        {
            var byItem = pending.Values.OrderBy(field => field.Position).ToLookup(field => field.Item);
            var position = 0;
            // Vacate the unique position range before assigning its permutation. Both writes roll back together.
            await selected.ExecuteUpdateAsync(setters => setters.SetProperty(f => f.Position, f => -f.Position - 1), token);
            foreach (var field in order.SelectMany(item => byItem[item]))
                pending[(field.Item, field.Key)] = field with { Position = position++ };
        }

        foreach (var (key, field) in fields)
        {
            var tracked = db.Entry(field);
            // EF sorts updates using original unique-index values. The set-based write moved those values.
            if (order != null) tracked.Property(f => f.Position).OriginalValue = -field.Position - 1;
            tracked.CurrentValues.SetValues(pending[key]);
        }
        db.AddRange(added);
        return null;
    }

    private static (DraftFieldRow Field, string? Error) Apply(DraftFieldRow field, DraftCommand command,
        CurrentField? source, Dictionary<Guid, WordingOptionRow> options, List<WordingOptionRow> added)
    {
        switch (command.Action)
        {
            case "hide": return (field with { Hidden = true }, null);
            case "show": return (field with { Hidden = false }, null);
            case "lock": return (field with { Locked = true }, null);
            case "unlock": return (field with { Locked = false }, null);
            case "reset": return (field with { Replacement = null }, null);
        }

        if (field.SourceRecord.HasValue && source is null) return (field, "SOURCE_UNAVAILABLE");
        if (command.Action is "adopt-source" or "keep-local")
        {
            if (command.Action == "keep-local" && source is { AllowsWording: false }) return (field, "PROTECTED_FIELD");
            return source != null && source.Version == command.SourceVersion
                ? (field with { SourceVersion = source.Version, Replacement = command.Text }, null)
                : (field, "VERSION_MISMATCH");
        }

        if (source is { AllowsWording: false }) return (field, "PROTECTED_FIELD");
        if (command.Action == "replace") return (field with { Replacement = command.Text }, null);
        if (field.SourceRecord is not Guid record || source is null) return (field, "INVALID_DRAFT");
        var optionId = command.Option!.Value;
        if (command.Action == "save-option")
        {
            if (field.SourceVersion != source.Version) return (field, "STALE_OPTION");
            if (field.Replacement is null) return (field, "INVALID_DRAFT");
            var option = new WordingOptionRow(field.WorkspaceId, optionId, record, source.Version,
                field.Key, command.Text!, field.Replacement);
            if (!options.TryAdd(optionId, option)) return (field, "KEY_REUSED");
            added.Add(option);
            return (field, null);
        }

        if (!options.TryGetValue(optionId, out var saved) || saved.Record != record || saved.Key != field.Key)
            return (field, "NOT_FOUND");
        return saved.SourceVersion == source.Version && saved.SourceVersion == field.SourceVersion
            ? (field with { Replacement = saved.Text }, null)
            : (field, "STALE_OPTION");
    }

    public async Task<IReadOnlyList<WordingOption>?> OptionsAsync(Owner owner, Guid id, Guid item, string key, Guid? after,
        CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return null;
        var field = await Fields(owner, id).SingleOrDefaultAsync(f => f.Item == item && f.Key == key, token);
        if (field is null) return null;
        if (field.SourceRecord is not Guid record) return [];
        var current = (await LatestFieldsAsync(owner, [record], token)).GetValueOrDefault((record, key));
        var version = current is { AllowsWording: true } ? current.Version : (int?)null;
        var options = db.Set<WordingOptionRow>().Where(o => o.WorkspaceId == owner.Workspace && o.Record == record && o.Key == key);
        if (after is { } cursor) options = options.Where(o => o.Id.CompareTo(cursor) > 0);
        return await options.OrderBy(o => o.Id).Take(IDrafts.PageSize)
            .Select(o => new WordingOption(o.Id, o.Name, o.Text, o.SourceVersion,
                o.SourceVersion != version || o.SourceVersion != field.SourceVersion)).ToListAsync(token);
    }
}
