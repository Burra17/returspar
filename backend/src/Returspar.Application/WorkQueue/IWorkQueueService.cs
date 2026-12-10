namespace Returspar.Application.WorkQueue;

public interface IWorkQueueService
{
    Task<WorkQueueResponse> GetQueueAsync(string technicianId, CancellationToken cancellationToken);

    // Null om lagret inte finns. Kastar NotOwnerException (403) och InvalidStatusTransitionException (409).
    Task<QueueCard?> StartAsync(int bearingId, string technicianId, CancellationToken cancellationToken);
}
