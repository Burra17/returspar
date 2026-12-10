namespace Returspar.Application.Inspection;

// US-2.2 och vy 8 Inspektion. Null betyder att lagret inte finns (404).
public interface IInspectionService
{
    Task<InspectionResponse?> GetAsync(int bearingId, CancellationToken cancellationToken);

    // NotOwnerException (403) om en annan tekniker äger lagret, InvalidStatusTransitionException (409) om
    // lagret inte är mottaget, till exempel för att beslutet redan är fattat.
    Task<InspectionResponse?> DecideAsync(
        int bearingId, RecordDecisionRequest request, string technicianId, CancellationToken cancellationToken);
}
