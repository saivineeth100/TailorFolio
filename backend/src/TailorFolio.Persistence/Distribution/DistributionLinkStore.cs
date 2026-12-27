using System.Security.Cryptography;
using System.Text.Json.Nodes;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Operations;
using TailorFolio.Persistence.Operations;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Persistence.Distribution;

internal sealed record DistributionLinkRow(Guid WorkspaceId, Guid Distribution, Guid Occurrence, string Slot,
    string Destination, LinkDelivery Mode, string? Reference, DateTimeOffset ExpiresAt, bool Disabled = false);

internal sealed partial class DistributionStore
{
    private const int MaxLinkChoices = 256;

    private static Dictionary<string, LinkDelivery>? LinkChoices(IReadOnlyList<DistributionLinkChoice>? choices)
    {
        if (choices?.Count > MaxLinkChoices) return null;
        Dictionary<string, LinkDelivery> result = new(StringComparer.Ordinal);
        foreach (var choice in choices ?? [])
        {
            if (choice?.Slot is not { Length: > 0 and <= 64 } slot || !Enum.IsDefined(choice.Mode) ||
                !result.TryAdd(slot, choice.Mode)) return null;
        }
        return result;
    }

    private (string Bundle, List<DistributionLinkRow> Rows)? PlanLinks(Owner owner, Guid id,
        string bundle, DateTimeOffset expires, Dictionary<string, LinkDelivery> choices)
    {
        // Modify the destination inventory only. Keep the approved text, layout and logical link handles intact.
        var package = JsonNode.Parse(bundle, documentOptions: new() { MaxDepth = 128 });
        if (package?["document"]?["destinations"] is not JsonArray destinations) return null;
        Dictionary<string, LinkDelivery> remaining = new(choices, StringComparer.Ordinal);
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<DistributionLinkRow> rows = [];
        var publishChanges = choices.Values.Any(mode => mode != LinkDelivery.Direct);
        JsonArray published = [];
        foreach (var entry in destinations)
        {
            if (entry?["handle"]?.GetValue<string>() is not { } slot || !seen.Add(slot) ||
                entry["destination"]?.GetValue<string>() is not { } destination) return null;
            var web = DocumentDestinations.Web(destination);
            if (web is null && !DocumentDestinations.IsDirectContact(destination)) return null;
            remaining.Remove(slot, out var mode);
            if (mode != LinkDelivery.Direct && web is null) return null;
            string? reference = null;
            if (mode == LinkDelivery.Unmeasured)
            {
                if (linkOrigin.Value is not { } origin) return null;
                reference = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SecretBytes));
                published.Add(new JsonObject { ["handle"] = slot, ["destination"] = new Uri(origin, LinkPath(reference)).AbsoluteUri });
            }
            else if (publishChanges && mode == LinkDelivery.Direct)
            {
                published.Add(entry.DeepClone());
            }
            rows.Add(new(owner.Workspace, id, Guid.NewGuid(), slot, destination, mode, reference, expires));
        }

        if (remaining.Count != 0) return null;
        if (publishChanges)
        {
            package["document"]!["destinations"] = published;
            bundle = package.ToJsonString(new() { MaxDepth = 128 });
        }
        return (bundle, rows);
    }

    private async Task<bool> SameChoicesAsync(Owner owner, Guid id, Dictionary<string, LinkDelivery> choices,
        CancellationToken token)
    {
        var saved = await OwnedLinks(owner, id).Select(row => new { row.Slot, row.Mode })
            .ToDictionaryAsync(row => row.Slot, row => row.Mode, token);
        return saved.Values.Count(mode => mode != LinkDelivery.Direct) ==
            choices.Values.Count(mode => mode != LinkDelivery.Direct) &&
            choices.All(choice => saved.TryGetValue(choice.Key, out var mode) && mode == choice.Value);
    }

    public async Task<IReadOnlyList<DistributionLink>?> ReadLinksAsync(Owner owner, Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token) ||
            !await Owned(owner, id).AnyAsync(token)) return null;
        var rows = await OwnedLinks(owner, id).OrderBy(row => row.Slot).ToArrayAsync(token);
        return rows.Select(row => new DistributionLink(row.Occurrence, row.Slot, row.Destination,
            row.Mode, row.Reference is { } reference ? LinkPath(reference) : null,
            row.Disabled || row.Mode == LinkDelivery.Disabled)).ToArray();
    }

    public async Task<bool> DisableLinkAsync(Owner owner, Guid id, Guid occurrence, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        if (!await OperationsStore.AuthorizeWebAsync(db, owner, clock, token)) return false;
        var updated = await OwnedLinks(owner, id)
            .Where(row => row.Occurrence == occurrence && row.Mode == LinkDelivery.Unmeasured)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Disabled, true), token);
        await tx.CommitAsync(token);
        return updated > 0;
    }

    public async Task<string?> ResolveLinkAsync(string reference, CancellationToken token)
    {
        if (!ValidReference(reference)) return null;
        await using var tx = await db.Database.BeginTransactionAsync(token);
        // A pooled database connection must lose its anonymous scope when this transaction ends.
        await db.Database.ExecuteSqlAsync($"""SELECT set_config('app.link_ref', {reference}, true)""", token);
        var now = clock.GetUtcNow();
        var destination = await db.Set<DistributionLinkRow>().AsNoTracking()
            .Where(row => row.Reference == reference && row.Mode == LinkDelivery.Unmeasured &&
                !row.Disabled && row.ExpiresAt > now)
            .Select(row => row.Destination).SingleOrDefaultAsync(token);
        return destination is null ? null : DocumentDestinations.Web(destination);
    }

    private IQueryable<DistributionLinkRow> OwnedLinks(Owner owner, Guid id) =>
        db.Set<DistributionLinkRow>().AsNoTracking().Where(row => row.WorkspaceId == owner.Workspace && row.Distribution == id);

    private static string LinkPath(string reference) => "/l/" + reference;
}
