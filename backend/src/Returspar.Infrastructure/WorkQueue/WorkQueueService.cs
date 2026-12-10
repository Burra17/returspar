using Returspar.Application.WorkQueue;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.WorkQueue;

public sealed class WorkQueueService(RetursparDbContext db, TimeProvider time) : IWorkQueueService
{
    public Task<WorkQueueResponse> GetQueueAsync(string technicianId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<QueueCard?> StartAsync(int bearingId, string technicianId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
