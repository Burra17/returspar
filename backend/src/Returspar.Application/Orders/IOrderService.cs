namespace Returspar.Application.Orders;

public interface IOrderService
{
    // US-1.2. Nyast först. Vilka ordrar som syns avgörs av filtret på företag, inte av anroparen.
    Task<IReadOnlyList<OrderSummaryResponse>> GetOrdersAsync(CancellationToken cancellationToken);

    // US-1.1. Kastar ValidationException med felen per fält om ordern inte går att skapa.
    Task<CreateOrderResponse> CreateAsync(
        int customerId, string userId, CreateOrderRequest request, CancellationToken cancellationToken);
}
