using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Returspar.Application.Orders;
using Returspar.Domain.Bearings;
using Returspar.Domain.Orders;
using Returspar.Infrastructure.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Orders;

public sealed class OrderService(
    RetursparDbContext db,
    IValidator<CreateOrderRequest> validator,
    TimeProvider time,
    ILogger<OrderService> logger) : IOrderService
{
    public async Task<IReadOnlyList<OrderSummaryResponse>> GetOrdersAsync(CancellationToken cancellationToken)
    {
        var orders = await db.ReturnOrders
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.CustomerReference,
                o.CreatedAt,
                Statuses = o.Bearings.Select(b => b.Status).ToList(),
            })
            .ToListAsync(cancellationToken);

        return orders
            .Select(o => new OrderSummaryResponse(
                o.Id,
                o.OrderNumber,
                o.CustomerReference,
                o.CreatedAt,
                o.Statuses.Count,
                CountByStatus(o.Statuses)))
            .ToList();
    }

    public async Task<OrderDetailResponse?> GetOrderAsync(int id, string viewerId, CancellationToken cancellationToken)
    {
        // Filtret på företag gäller ReturnOrders, så ett annat företags order blir null här, precis som en
        // order som inte finns (MB-1).
        var order = await db.ReturnOrders
            .Where(o => o.Id == id)
            .Select(o => new { o.Id, o.OrderNumber, o.CustomerReference, o.CreatedAt })
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        if (order is null)
        {
            return null;
        }

        await RecordViewAsync(order.Id, viewerId, cancellationToken);

        // Bara det kunden får se (MB-2): att ett lager inte var anmält, men inte teknikerns kommentar om det.
        // I den ordning kunden anmälde lagren, och de som inte var anmälda sist.
        var bearings = await (
                from bearing in db.Bearings().Where(b => b.ReturnOrderId == id)
                join type in db.BearingTypes on bearing.BearingTypeId equals type.Id
                orderby bearing.Unannounced, bearing.Id
                select new
                {
                    bearing.Id,
                    bearing.SerialNumber,
                    TypeName = type.Name,
                    bearing.Size,
                    bearing.Status,
                    Outcome = bearing.Decisions.Where(d => d.IsCurrent).Select(d => (DecisionOutcome?)d.Outcome).FirstOrDefault(),
                    bearing.Unannounced,
                })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return new OrderDetailResponse(
            order.Id,
            order.OrderNumber,
            order.CustomerReference,
            order.CreatedAt,
            CountByStatus(bearings.Select(b => b.Status)),
            bearings.Select(b => new OrderBearingResponse(
                    b.Id, b.SerialNumber, b.TypeName, b.Size, b.Status.ToString(), b.Outcome?.ToString(), b.Unannounced))
                .ToList());
    }

    public async Task<CustomerBearingResponse?> GetBearingAsync(
        int orderId, int bearingId, string viewerId, CancellationToken cancellationToken)
    {
        // Lagret hämtas genom ordern, så att filtret på företag gäller (MB-1), och måste höra till just den
        // ordern. Projektionen väljer bara det kunden får se (MB-2): ingen tekniker, ingen intern kommentar
        // och ingen motivering.
        var found = await (
                from bearing in db.Bearings().Where(b => b.Id == bearingId && b.ReturnOrderId == orderId)
                join order in db.ReturnOrders on bearing.ReturnOrderId equals order.Id
                join type in db.BearingTypes on bearing.BearingTypeId equals type.Id
                select new
                {
                    bearing.Id,
                    bearing.SerialNumber,
                    TypeName = type.Name,
                    bearing.Size,
                    order.OrderNumber,
                    bearing.Status,
                    Decision = bearing.Decisions
                        .Where(d => d.IsCurrent)
                        .Select(d => new { d.Outcome, d.DamageClass, d.DamageTypes, d.CustomerComment, d.DecidedAt })
                        .FirstOrDefault(),
                    DecisionCount = bearing.Decisions.Count(),
                    Timeline = bearing.StatusChanges
                        .OrderBy(c => c.ChangedAt)
                        .ThenBy(c => c.Id)
                        .Select(c => new { c.ToStatus, c.ChangedAt })
                        .ToList(),
                })
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        if (found is null)
        {
            return null;
        }

        await RecordViewAsync(orderId, viewerId, cancellationToken);

        var decision = found.Decision is null
            ? null
            : new CustomerDecisionResponse(
                found.Decision.Outcome.ToString(),
                found.Decision.DamageClass,
                found.Decision.DamageTypes.Select(t => t.ToString()).ToList(),
                found.Decision.CustomerComment,
                found.Decision.DecidedAt);
        return new CustomerBearingResponse(
            found.Id,
            found.SerialNumber,
            found.TypeName,
            found.Size,
            found.OrderNumber,
            found.Status.ToString(),
            decision,
            // Fler än ett beslut betyder att det har ändrats (US-2.3).
            found.DecisionCount > 1,
            found.Timeline.Select(s => new TimelineStepResponse(s.ToStatus.ToString(), s.ChangedAt)).ToList());
    }

    // Antal lager per status, i statusflödets ordning som enumen: Registrerad före Mottagen och så vidare.
    private static Dictionary<string, int> CountByStatus(IEnumerable<BearingStatus> statuses) =>
        statuses.Order().GroupBy(s => s.ToString()).ToDictionary(g => g.Key, g => g.Count());

    public async Task<CreateOrderResponse> CreateAsync(
        int customerId, string userId, CreateOrderRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        // Valideringen har nekat tomma rader, så listan har inga null nu.
        var bearings = request.Bearings!.Select(b => b!).ToList();

        var unknownTypes = await db.UnknownBearingTypeFailuresAsync(
            bearings.Select(b => b.BearingTypeId).ToList(), "Bearings", cancellationToken);
        if (unknownTypes.Count > 0)
        {
            throw new ValidationException(unknownTypes);
        }

        var order = ReturnOrder.Create(
            customerId,
            userId,
            request.ContactPerson!,
            request.CustomerReference,
            bearings.Select(b => new NewBearing(b.BearingTypeId, b.Size!, b.SerialNumber!)).ToList(),
            time.GetUtcNow());

        db.ReturnOrders.Add(order);
        await db.SaveChangesAsync(cancellationToken);

        return new CreateOrderResponse(order.Id, order.OrderNumber);
    }

    // Mätvärde 2: kunden följde ordern i appen i stället för att ringa. Bara efter att filtret hittat ordern, så
    // ett annat företags order ger ingen rad (MB-1). Mätningen får aldrig ta kundens vy med sig: går raden inte
    // att spara loggas det och kunden får svaret ändå. Ett avbrutet anrop avbryts som vanligt.
    private async Task RecordViewAsync(int orderId, string viewerId, CancellationToken cancellationToken)
    {
        var view = new OrderView(orderId, viewerId, time.GetUtcNow());
        db.OrderViews.Add(view);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            db.Entry(view).State = EntityState.Detached;
            logger.LogWarning(ex, "Öppningen av order {OrderId} kunde inte sparas. Kunden får svaret ändå.", orderId);
        }
    }
}