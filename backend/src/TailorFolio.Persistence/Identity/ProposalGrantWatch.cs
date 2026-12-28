using Microsoft.Extensions.DependencyInjection;
using TailorFolio.Application.Grants;
using TailorFolio.Application.Proposals;

namespace TailorFolio.Persistence.Identity;

internal sealed class ProposalGrantWatch(IServiceScopeFactory scopes, TimeProvider clock) : IProposalGrantWatch
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);
    private static readonly IReadOnlySet<string> Actions = new HashSet<string>(StringComparer.Ordinal) { "tailor_resume" };

    public async Task WaitForRevocationAsync(Delegation delegation, CancellationToken token)
    {
        using var timer = new PeriodicTimer(CheckInterval, clock);
        while (await timer.WaitForNextTickAsync(token))
        {
            // Check committed state in a separate scope while the outbound call is in flight.
            await using var scope = scopes.CreateAsyncScope();
            var grants = scope.ServiceProvider.GetRequiredService<IGrants>();
            if ((await grants.DiscoverAsync(delegation, Actions, token)).Count == 0) return;
        }
    }
}
