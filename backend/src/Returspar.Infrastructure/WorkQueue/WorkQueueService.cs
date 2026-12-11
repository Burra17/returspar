using Microsoft.EntityFrameworkCore;
using Returspar.Application.WorkQueue;
using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Infrastructure.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.WorkQueue;

public sealed class WorkQueueService(RetursparDbContext db, TimeProvider time) : IWorkQueueService
{
    public async Task<WorkQueueResponse> GetQueueAsync(string technicianId, CancellationToken cancellationToken)
    {
        // Mottagna lager som jag äger, och mottagna lager som ingen äger. En kollegas påbörjade lager kommer
        // aldrig med. Sorteringen görs i databasen, där indexet på (Status, OwnerId, ReceivedAt) hjälper.
        var mine = await Cards(db.Bearings()
                .Where(b => b.Status == BearingStatus.Received && b.OwnerId == technicianId)
                .OrderBy(b => b.StartedAt).ThenBy(b => b.Id))
            .ToListAsync(cancellationToken);
        var waiting = await Cards(db.Bearings()
                .Where(b => b.Status == BearingStatus.Received && b.OwnerId == null)
                .OrderBy(b => b.ReceivedAt).ThenBy(b => b.Id))
            .ToListAsync(cancellationToken);
        var inProgress = await WorkCards(db.Bearings()
                .Where(b => b.OwnerId == technicianId
                    && (b.Status == BearingStatus.Inspected || b.Status == BearingStatus.InProgress)))
            .ToListAsync(cancellationToken);

        var now = time.GetUtcNow();
        return new WorkQueueResponse(
            mine.Select(c => WithDaysWaiting(c, now)).ToList(),
            waiting.Select(c => WithDaysWaiting(c, now)).ToList(),
            // Bara mina lager, så listan är kort och sorteras här, efter frågan.
            inProgress.OrderBy(c => c.StatusChangedAt).ThenBy(c => c.BearingId)
                .Select(c => c with { DaysInStatus = WholeDaysSince(c.StatusChangedAt, now) }).ToList());
    }

    public async Task<QueueCard?> StartAsync(int bearingId, string technicianId, CancellationToken cancellationToken)
    {
        var bearing = await db.Bearings().SingleOrDefaultAsync(b => b.Id == bearingId, cancellationToken);
        if (bearing is null)
        {
            return null;
        }

        var now = time.GetUtcNow();
        try
        {
            // Domänen kontrollerar status före ägare: ett lager som gått vidare i flödet ger 409, även om en
            // kollega äger det.
            bearing.Start(technicianId, now);
        }
        catch (NotOwnerException)
        {
            throw await db.OwnedByAsync(bearing.OwnerId!, cancellationToken);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // En kollega startade lagret efter att vi läste det (versionen, xmin, hann ändras).
            throw new InvalidStatusTransitionException("En annan tekniker hann starta lagret.");
        }

        var card = await Cards(db.Bearings().Where(b => b.Id == bearingId)).SingleAsync(cancellationToken);
        return WithDaysWaiting(card, now);
    }

    // Kort för lagren i den ordning de kommer. Antal dagar räknas efter frågan, med serverns klocka.
    private IQueryable<QueueCard> Cards(IQueryable<Bearing> bearings) =>
        from bearing in bearings
        join order in db.ReturnOrders on bearing.ReturnOrderId equals order.Id
        join type in db.BearingTypes on bearing.BearingTypeId equals type.Id
        join customer in db.Customers on order.CustomerId equals customer.Id
        select new QueueCard(
            bearing.Id, bearing.SerialNumber, type.Name, customer.Name, order.OrderNumber,
            bearing.ReceivedAt!.Value, 0, bearing.StartedAt);

    // US-2.6: lagren efter beslutet, med tidpunkten för senaste steget från historiken.
    private IQueryable<WorkCard> WorkCards(IQueryable<Bearing> bearings) =>
        from bearing in bearings
        join order in db.ReturnOrders on bearing.ReturnOrderId equals order.Id
        join type in db.BearingTypes on bearing.BearingTypeId equals type.Id
        join customer in db.Customers on order.CustomerId equals customer.Id
        join latest in db.LatestStatusChanges() on bearing.Id equals latest.BearingId
        select new WorkCard(
            bearing.Id, bearing.SerialNumber, type.Name, customer.Name, order.OrderNumber, bearing.Status.ToString(),
            latest.ChangedAt, 0);

    // Hela dygn sedan lagret togs emot, avrundat nedåt. Ingen tidszon behövs. Aldrig under noll, även om
    // klockorna skulle skilja sig åt.
    private static QueueCard WithDaysWaiting(QueueCard card, DateTimeOffset now) =>
        card with { DaysWaiting = WholeDaysSince(card.ReceivedAt, now) };

    private static int WholeDaysSince(DateTimeOffset since, DateTimeOffset now) =>
        Math.Max(0, (int)Math.Floor((now - since).TotalDays));
}
