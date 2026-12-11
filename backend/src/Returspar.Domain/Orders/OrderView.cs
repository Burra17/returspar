namespace Returspar.Domain.Orders;

// Mätvärde 2 (docs/06): att en kund öppnade ordern eller ett av dess lager i appen. En rad per öppning. Raderna
// ändras aldrig, och översikten frågar bara om en order har minst en.
public class OrderView
{
    private OrderView()
    {
    }

    public OrderView(int returnOrderId, string userId, DateTimeOffset viewedAt)
    {
        ReturnOrderId = returnOrderId;
        UserId = userId;
        ViewedAt = viewedAt;
    }

    public int Id { get; private set; }
    public int ReturnOrderId { get; private set; }
    public string UserId { get; private set; } = null!;
    public DateTimeOffset ViewedAt { get; private set; }
}