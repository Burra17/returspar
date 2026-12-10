namespace Returspar.Application.Receiving;

// US-2.1: det teknikern ser när paketet öppnas. Företagets namn behövs för att känna igen paketet.
public sealed record ReceivingOrderResponse(
    int Id,
    string OrderNumber,
    string CustomerName,
    string ContactPerson,
    string? CustomerReference,
    DateTimeOffset? ReceivedAt,
    IReadOnlyList<ReceivingBearingResponse> Bearings);

public sealed record ReceivingBearingResponse(
    int Id,
    string BearingTypeName,
    string Size,
    string SerialNumber,
    string Status,
    string? ReceiptComment);
