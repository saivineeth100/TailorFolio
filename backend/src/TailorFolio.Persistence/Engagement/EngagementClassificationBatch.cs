using Npgsql;
using TailorFolio.Application.Distribution;
using TailorFolio.Application.Engagement;
using TailorFolio.Persistence.Distribution;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Engagement;

/// <summary>Appends one classification per retained web observation and active classifier version.</summary>
public sealed class EngagementClassificationBatch(AccountContext db, TimeProvider clock, MeasurementPolicy policy)
{
    private const int BatchSizePerSource = 50;

    public async Task CheckAccessAsync(CancellationToken token)
    {
        var now = clock.GetUtcNow();
        await WebCandidates(now).Take(0).ToArrayAsync(token);
        await LinkCandidates(now).Take(0).ToArrayAsync(token);
    }

    public async Task<int> ProcessAsync(CancellationToken token)
    {
        if (!policy.Available) return 0;

        for (var attempt = 0; ; attempt++)
        {
            var now = clock.GetUtcNow();
            var web = await WebCandidates(now).Take(BatchSizePerSource).ToArrayAsync(token);
            var links = await LinkCandidates(now).Take(BatchSizePerSource).ToArrayAsync(token);
            if (web.Length + links.Length == 0) return 0;

            // Surface approval is deferred to I12. The stored decisions do not infer a human from receipt of a signal.
            var decision = EngagementClassifier.Decide(EngagementEvidence.None, now);
            var rows = web.Concat(links).Select(candidate => new EngagementDecisionRow(candidate.WorkspaceId, Guid.NewGuid(),
                candidate.Distribution, candidate.Navigation, candidate.Occurrence, candidate.Intent, decision.RuleVersion,
                decision.Classification, decision.Reason, decision.DecidedAt, decision.Automation)).ToArray();
            db.AddRange(rows);
            try
            {
                await db.SaveChangesAsync(token);
                return rows.Length;
            }
            catch (DbUpdateException error) when (attempt == 0 && CanRetry(error))
            {
                // A competing worker or retention sweep can win between discovery and the insert.
            }
            finally
            {
                foreach (var row in rows) db.Entry(row).State = EntityState.Detached;
            }
        }
    }

    private IQueryable<Candidate> WebCandidates(DateTimeOffset now)
    {
        var decisions = db.Set<EngagementDecisionRow>();
        return db.Set<WebPageRequest>().AsNoTracking()
            .Where(row => row.ObservedAt <= now && row.DetailUntil > now && !decisions.Any(decision =>
                decision.WorkspaceId == row.WorkspaceId && decision.Distribution == row.Distribution &&
                decision.Navigation == row.Navigation && decision.RuleVersion == EngagementClassifier.RuleVersion))
            .OrderBy(row => row.ObservedAt).ThenBy(row => row.WorkspaceId).ThenBy(row => row.Distribution)
            .ThenBy(row => row.Navigation)
            .Select(row => new Candidate(row.WorkspaceId, row.Distribution, row.Navigation, null, null));
    }

    private IQueryable<Candidate> LinkCandidates(DateTimeOffset now)
    {
        var decisions = db.Set<EngagementDecisionRow>();
        return db.Set<WebLinkRequest>().AsNoTracking()
            .Where(row => !row.Pending && row.ObservedAt <= now && row.DetailUntil > now && !decisions.Any(decision =>
                decision.WorkspaceId == row.WorkspaceId && decision.Distribution == row.Distribution &&
                decision.Occurrence == row.Occurrence && decision.Intent == row.Intent &&
                decision.RuleVersion == EngagementClassifier.RuleVersion))
            .OrderBy(row => row.ObservedAt).ThenBy(row => row.WorkspaceId).ThenBy(row => row.Distribution)
            .ThenBy(row => row.Occurrence).ThenBy(row => row.Intent)
            .Select(row => new Candidate(row.WorkspaceId, row.Distribution, null, row.Occurrence, row.Intent));
    }

    private static bool CanRetry(DbUpdateException error) => error.InnerException is PostgresException
    { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "engagement_navigation_version" or "engagement_link_version" }
    or PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.InsufficientPrivilege };

    private sealed record Candidate(Guid WorkspaceId, Guid Distribution, Guid? Navigation, Guid? Occurrence, Guid? Intent);
}
