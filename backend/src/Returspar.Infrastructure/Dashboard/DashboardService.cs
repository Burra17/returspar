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
            await FollowedInAppAsync(cancellationToken));
    }

    // Mätvärde 2: ordrar med ett lager som tagits emot under perioden, och om kunden har öppnat dem efter att
    // ett lager togs emot. En order som bara är registrerad har inget att fråga om än.
    private async Task<FollowedInAppResponse> FollowedInAppAsync(CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow().AddDays(-FollowedInApp.PeriodDays);
        var viewedPerOrder = await db.ReturnOrders
            .Where(o => o.Bearings.Any(b => b.StatusChanges.Any(c => c.ToStatus == BearingStatus.Received && c.ChangedAt >= since)))
            .Select(o => db.OrderViews.Any(v => v.ReturnOrderId == o.Id
                && o.Bearings.Any(b => b.StatusChanges.Any(c => c.ToStatus == BearingStatus.Received && c.ChangedAt <= v.ViewedAt))))
            .ToListAsync(cancellationToken);

        var followed = viewedPerOrder.Count(viewed => viewed);
        return new FollowedInAppResponse(
            FollowedInApp.PeriodDays, FollowedInApp.Percent(followed, viewedPerOrder.Count), followed, viewedPerOrder.Count);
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