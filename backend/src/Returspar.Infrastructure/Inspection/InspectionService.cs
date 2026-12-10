using Returspar.Application.Inspection;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Inspection;

public sealed class InspectionService(RetursparDbContext db, TimeProvider time) : IInspectionService
{
    public Task<InspectionResponse?> GetAsync(int bearingId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<InspectionResponse?> DecideAsync(
        int bearingId, RecordDecisionRequest request, string technicianId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
