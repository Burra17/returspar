using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.Orders;
using Returspar.Domain.Orders;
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
                // I statusflödets ordning, som enumen: Registrerad före Mottagen och så vidare.
                o.Statuses.Order().GroupBy(s => s.ToString()).ToDictionary(g => g.Key, g => g.Count())))
            .ToList();
    }

    public async Task<CreateOrderResponse> CreateAsync(
        int customerId, string userId, CreateOrderRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        // Valideringen har nekat tomma rader, så listan har inga null nu.
        var bearings = request.Bearings!.Select(b => b!).ToList();

        // En lagertyp som inte finns kan bara kontrolleras mot databasen.
        var requestedTypes = bearings.Select(b => b.BearingTypeId).Distinct().ToList();
        var knownTypes = await db.BearingTypes
            .Where(t => requestedTypes.Contains(t.Id))
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);
        var unknownTypes = bearings
            .Select((b, i) => (b.BearingTypeId, Index: i))
            .Where(b => !knownTypes.Contains(b.BearingTypeId))
            .Select(b => new ValidationFailure($"Bearings[{b.Index}].BearingTypeId", "Välj en lagertyp i listan."))
            .ToList();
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
