using Returspar.Application.Bearings;

namespace Returspar.Application.Orders;

// US-1.1. Fälten är nullbara så att valideringen, och inte modellbindningen, säger vad som saknas.
// Företag och status finns inte här: de kommer från inloggningen och domänen (MB-5).
public sealed record CreateOrderRequest(
    string? ContactPerson,
    string? CustomerReference,
    IReadOnlyList<CreateOrderBearing?>? Bearings);

public sealed record CreateOrderBearing(int BearingTypeId, string? Size, string? SerialNumber) : IBearingRow;

public sealed record CreateOrderResponse(int Id, string OrderNumber);
