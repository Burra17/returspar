using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.Orders;
using Returspar.Domain.Bearings;
using Returspar.Domain.Orders;
using Returspar.Infrastructure.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Orders;

public sealed class OrderService(
    RetursparDbContext db,
    IValidator<CreateOrderRequest> validator,
    TimeProvider time) : IOrderService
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

    public async Task<OrderDetailResponse?> GetOrderAsync(int id, CancellationToken cancellationToken)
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

    public Task<CustomerBearingResponse?> GetBearingAsync(
        int orderId, int bearingId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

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
}
