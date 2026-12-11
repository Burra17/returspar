using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.SavedSteel;
using Returspar.Domain.Bearings;
using Returspar.Infrastructure.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.SavedSteel;

public sealed class SavedSteelService(RetursparDbContext db, TimeProvider time) : ISavedSteelService
{
    public async Task<IReadOnlyList<SavedSteelResponse>> GetAsync(CancellationToken cancellationToken)
    {
        var now = TimeZoneInfo.ConvertTime(time.GetUtcNow(), SavedSteelPeriod.TimeZone);
        var firstMonth = new DateTime(now.Year, now.Month, 1).AddMonths(-(SavedSteelPeriod.Months - 1));
        // Npgsql tar bara emot tider i UTC.
        var since = new DateTimeOffset(firstMonth, SavedSteelPeriod.TimeZone.GetUtcOffset(firstMonth)).ToUniversalTime();

        // Villkoren är SavedSteelRule.Counts skrivet så att EF kan göra SQL av dem: lagret är skickat tillbaka
        // och det gällande beslutet är Renovera. Lagren går via ordrarna, så kunden ser bara sitt företag (MB-1).
        var returned = await (
                from bearing in db.Bearings()
                join order in db.ReturnOrders on bearing.ReturnOrderId equals order.Id
                join customer in db.Customers on order.CustomerId equals customer.Id
                join type in db.BearingTypes on bearing.BearingTypeId equals type.Id
                where bearing.Status == BearingStatus.ReturnedToCustomer
                    && bearing.Decisions.Any(d => d.IsCurrent && d.Outcome == DecisionOutcome.Refurbish)
                let returnedAt = bearing.StatusChanges
                    .Where(c => c.ToStatus == BearingStatus.ReturnedToCustomer)
                    .Max(c => c.ChangedAt)
                where returnedAt >= since
                select new { CustomerName = customer.Name, ReturnedAt = returnedAt, type.WeightKg })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // Månaden räknas från när lagret skickades tillbaka, i svensk tid.
        return returned
            .GroupBy(r => (r.CustomerName, Month: MonthOf(r.ReturnedAt)))
            .Select(g => new SavedSteelResponse(g.Key.CustomerName, g.Key.Month, g.Sum(r => SavedSteelRule.KgFor(r.WeightKg))))
            .OrderByDescending(r => r.Month)
            .ThenBy(r => r.CustomerName)
            .ToList();
    }

    private static string MonthOf(DateTimeOffset at) =>
        TimeZoneInfo.ConvertTime(at, SavedSteelPeriod.TimeZone).ToString("yyyy-MM", CultureInfo.InvariantCulture);
}