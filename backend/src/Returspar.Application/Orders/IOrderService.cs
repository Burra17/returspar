namespace Returspar.Application.Orders;

public interface IOrderService
{
    // US-1.1. Kastar ValidationException med felen per fält om ordern inte går att skapa.
    Task<CreateOrderResponse> CreateAsync(
        int customerId, string userId, CreateOrderRequest request, CancellationToken cancellationToken);
}
