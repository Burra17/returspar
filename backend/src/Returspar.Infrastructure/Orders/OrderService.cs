using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.Orders;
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
                // I statusflödets ordning, som enumen: Registrerad före Mottagen och så vidare.
                o.Statuses.Order().GroupBy(s => s.ToString()).ToDictionary(g => g.Key, g => g.Count())))
            .ToList();
    }

    public Task<OrderDetailResponse?> GetOrderAsync(int id, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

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
