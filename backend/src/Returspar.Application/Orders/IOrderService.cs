namespace Returspar.Application.Orders;

public interface IOrderService
{
    // US-1.2. Nyast först. Vilka ordrar som syns avgörs av filtret på företag, inte av anroparen.
    Task<IReadOnlyList<OrderSummaryResponse>> GetOrdersAsync(CancellationToken cancellationToken);

    // US-1.3. Null om ordern inte finns eller hör till ett annat företag: filtret gör att de ser likadana ut (MB-1).
    // En hittad order registreras som öppnad av viewerId (mätvärde 2).
    Task<OrderDetailResponse?> GetOrderAsync(int id, string viewerId, CancellationToken cancellationToken);

    // US-1.4. Null om lagret inte finns, hör till en annan order eller till ett annat företag (MB-1).
    // Ett hittat lager registrerar dess order som öppnad av viewerId (mätvärde 2).
    Task<CustomerBearingResponse?> GetBearingAsync(
        int orderId, int bearingId, string viewerId, CancellationToken cancellationToken);

    // US-1.1. Kastar ValidationException med felen per fält om ordern inte går att skapa.
    Task<CreateOrderResponse> CreateAsync(
        int customerId, string userId, CreateOrderRequest request, CancellationToken cancellationToken);
}
