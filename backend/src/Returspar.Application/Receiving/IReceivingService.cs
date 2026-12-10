namespace Returspar.Application.Receiving;

public interface IReceivingService
{
    // Null om ordernumret inte finns.
    Task<ReceivingOrderResponse?> GetByNumberAsync(string orderNumber, CancellationToken cancellationToken);

    // Null om ordern inte finns. Kastar ValidationException (400) och InvalidStatusTransitionException (409).
    Task<ReceivingOrderResponse?> ReceiveAsync(
        int orderId, string technicianId, ReceiveOrderRequest request, CancellationToken cancellationToken);
}
