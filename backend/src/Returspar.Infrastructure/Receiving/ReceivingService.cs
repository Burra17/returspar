using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Returspar.Application.Bearings;
using Returspar.Application.Receiving;
using Returspar.Domain.Common;
using Returspar.Domain.Orders;
using Returspar.Infrastructure.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Receiving;

public sealed class ReceivingService(
    RetursparDbContext db,
    IValidator<ReceiveOrderRequest> validator,
    TimeProvider time) : IReceivingService
{
    public async Task<ReceivingOrderResponse?> GetByNumberAsync(string orderNumber, CancellationToken cancellationToken)
    {
        var id = await db.ReturnOrders
            .Where(o => o.OrderNumber == orderNumber.Trim().ToUpperInvariant())
            .Select(o => (int?)o.Id)
            .SingleOrDefaultAsync(cancellationToken);
        return id is null ? null : await LoadResponseAsync(id.Value, cancellationToken);
    }

    public async Task<ReceivingOrderResponse?> ReceiveAsync(
        int orderId, string technicianId, ReceiveOrderRequest request, CancellationToken cancellationToken)
    {
        var order = await db.ReturnOrders
            .Include(o => o.Bearings)
            .SingleOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null)
        {
            return null;
        }

        // En mottagen order ger 409 innan något annat kontrolleras.
        order.EnsureCanBeReceived();
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var extras = request.ExtraBearings?.Select(e => e!).ToList() ?? [];
        await ThrowIfInvalidAgainstDatabaseAsync(order, request.ReceivedBearingIds!, extras, cancellationToken);

        var receivedIds = request.ReceivedBearingIds!.ToHashSet();
        order.Receive(
            order.Bearings.Where(b => receivedIds.Contains(b.Id)).ToList(),
            extras.Select(e => new UnexpectedBearing(e.BearingTypeId, e.Size!, e.SerialNumber!, e.Comment!)).ToList(),
            technicianId,
            time.GetUtcNow());

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsLostRace(ex))
        {
            throw new InvalidStatusTransitionException("Ordern är redan mottagen.");
        }

        return await LoadResponseAsync(order.Id, cancellationToken);
    }

    // En annan tekniker sparade sin mottagning först. Oftast märks det på versionen (xmin). Har båda lagt till
    // ett extra lager med samma serienummer kan det unika indexet slå till innan versionen kontrolleras.
    // Serienumren är redan kontrollerade mot ordern, så en dubblett här kan bara komma från en sådan kapplöpning.
    private static bool IsLostRace(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException
        || exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    // Det som bara går att kontrollera mot databasen: att lagren hör till ordern, att lagertyperna finns och att
    // ett extra lager inte har ett serienummer som redan står på ordern.
    private async Task ThrowIfInvalidAgainstDatabaseAsync(
        ReturnOrder order,
        IReadOnlyList<int> receivedIds,
        IReadOnlyList<ExtraBearingRequest> extras,
        CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();

        var orderBearingIds = order.Bearings.Select(b => b.Id).ToHashSet();
        if (receivedIds.Any(id => !orderBearingIds.Contains(id)))
        {
            failures.Add(new ValidationFailure("ReceivedBearingIds", "Ett avbockat lager hör inte till ordern."));
        }

        failures.AddRange(await db.UnknownBearingTypeFailuresAsync(
            extras.Select(e => e.BearingTypeId).ToList(), "ExtraBearings", cancellationToken));

        var orderSerials = order.Bearings.Select(b => b.SerialNumber).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < extras.Count; i++)
        {
            if (orderSerials.Contains(extras[i].SerialNumber!.Trim()))
            {
                failures.Add(new ValidationFailure(
                    $"ExtraBearings[{i}].SerialNumber", BearingRowRules.DuplicateSerialNumberMessage));
            }
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }
    }

    private async Task<ReceivingOrderResponse> LoadResponseAsync(int orderId, CancellationToken cancellationToken)
    {
        var order = await db.ReturnOrders
            .AsNoTracking()
            .Where(o => o.Id == orderId)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                CustomerName = db.Customers.Where(c => c.Id == o.CustomerId).Select(c => c.Name).Single(),
                o.ContactPerson,
                o.CustomerReference,
                o.ReceivedAt,
            })
            .SingleAsync(cancellationToken);

        var bearings = await db.ReturnOrders
            .AsNoTracking()
            .Where(o => o.Id == orderId)
            .SelectMany(o => o.Bearings)
            .OrderBy(b => b.Id)
            .Join(db.BearingTypes, b => b.BearingTypeId, t => t.Id, (b, t) => new ReceivingBearingResponse(
                b.Id, t.Name, b.Size, b.SerialNumber, b.Status.ToString(), b.ReceiptComment))
            .ToListAsync(cancellationToken);

        return new ReceivingOrderResponse(
            order.Id, order.OrderNumber, order.CustomerName, order.ContactPerson, order.CustomerReference,
            order.ReceivedAt, bearings);
    }
}
