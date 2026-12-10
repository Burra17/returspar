using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.Inspection;
using Returspar.Domain.Common;
using Returspar.Infrastructure.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Inspection;

public sealed class InspectionService(
    RetursparDbContext db,
    IValidator<RecordDecisionRequest> decisionValidator,
    IValidator<MoveBearingRequest> moveValidator,
    TimeProvider time) : IInspectionService
{
    public async Task<InspectionResponse?> GetAsync(int bearingId, CancellationToken cancellationToken)
    {
        var row = await (
                from bearing in db.Bearings().Where(b => b.Id == bearingId)
                join order in db.ReturnOrders on bearing.ReturnOrderId equals order.Id
                join type in db.BearingTypes on bearing.BearingTypeId equals type.Id
                join customer in db.Customers on order.CustomerId equals customer.Id
                select new
                {
                    bearing.Id,
                    bearing.SerialNumber,
                    bearing.Size,
                    TypeName = type.Name,
                    CustomerName = customer.Name,
                    order.OrderNumber,
                    bearing.Status,
                    bearing.ReceivedAt,
                    bearing.StartedAt,
                    bearing.ReceiptComment,
                    bearing.OwnerId,
                    OwnerEmail = db.Users.Where(u => u.Id == bearing.OwnerId).Select(u => u.Email).FirstOrDefault(),
                    Decision = bearing.Decisions.FirstOrDefault(d => d.IsCurrent),
                })
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        return new InspectionResponse(row.Id, row.SerialNumber, row.Size, row.TypeName, row.CustomerName,
            row.OrderNumber, row.Status.ToString(), default, row.ReceivedAt, row.StartedAt, row.OwnerId, row.OwnerEmail,
            row.ReceiptComment, row.Decision is null ? null : DecisionResponse.From(row.Decision));
    }

    public async Task<InspectionResponse?> DecideAsync(
        int bearingId, RecordDecisionRequest request, string technicianId, CancellationToken cancellationToken)
    {
        var bearing = await db.Bearings().SingleOrDefaultAsync(b => b.Id == bearingId, cancellationToken);
        if (bearing is null)
        {
            return null;
        }

        // Ägare och status före valideringen: en kollega får 403 och ett lager med beslut 409, oavsett vad
        // anropet innehåller (MB-3).
        try
        {
            bearing.EnsureCanDecide(technicianId);
        }
        catch (NotOwnerException) when (bearing.OwnerId is not null)
        {
            throw await db.OwnedByAsync(bearing.OwnerId, cancellationToken);
        }

        await decisionValidator.ValidateAndThrowAsync(request, cancellationToken);

        bearing.Decide(request.ToNewDecision(), technicianId, time.GetUtcNow());

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (LostRace.Is(ex))
        {
            // Lagret fick ett beslut efter att vi läste det, till exempel av ett dubbelklick som hann spara först.
            throw new InvalidStatusTransitionException("Lagret har redan ett beslut.");
        }

        return await GetAsync(bearingId, cancellationToken);
    }

    public Task<InspectionResponse?> MoveAsync(
        int bearingId, MoveBearingRequest request, string technicianId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}