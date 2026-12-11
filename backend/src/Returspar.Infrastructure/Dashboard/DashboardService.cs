using Microsoft.EntityFrameworkCore;
using Returspar.Application.Dashboard;
using Returspar.Domain.Bearings;
using Returspar.Infrastructure.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Dashboard;

public sealed class DashboardService(RetursparDbContext db, TimeProvider time) : IDashboardService
{
    public async Task<DashboardResponse> GetAsync(CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow().AddDays(-LeadTime.PeriodDays);

        // Huvudmåttet räknar lager som fått beslut under perioden och andrahandsmåttet lager som skickats
        // tillbaka under perioden (svar 9). Lager som legat länge räknas alltså med när de väl blir klara.
        var toDecision = await DurationsFromReceivedAsync(BearingStatus.Inspected, since, cancellationToken);
        var toReturned = await DurationsFromReceivedAsync(BearingStatus.ReturnedToCustomer, since, cancellationToken);

        return new DashboardResponse(
            new LeadTimeResponse(LeadTime.PeriodDays, Median(toDecision), Median(toReturned)),
            new FollowedInAppResponse(LeadTime.PeriodDays, null, 0, 0));
    }

    // Tiden från lagrets första Mottagen till dess första byte till status, för lager där bytet skedde efter since.
    private async Task<List<TimeSpan>> DurationsFromReceivedAsync(
        BearingStatus status, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var rows = await (
                from bearing in db.Bearings()
                let received = bearing.StatusChanges
                    .Where(c => c.ToStatus == BearingStatus.Received)
                    .Min(c => (DateTimeOffset?)c.ChangedAt)
                let reached = bearing.StatusChanges
                    .Where(c => c.ToStatus == status)
                    .Min(c => (DateTimeOffset?)c.ChangedAt)
                where received != null && reached != null && reached >= since
                select new { Received = received!.Value, Reached = reached!.Value })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.Select(r => r.Reached - r.Received).ToList();
    }

    private static MedianResponse Median(List<TimeSpan> durations) =>
        new(LeadTime.MedianDays(durations), durations.Count);
}