namespace Returspar.Application.Orders;

// US-1.3 Vy 3 Ordervy: ordern som kunden ser den. Inga interna fält: inte ägaren, inte teknikerns kommentarer
// (MB-2). Skadeklass, skadetyper och kommentaren till kunden kommer i lagrets egen vy med US-1.4.
public sealed record OrderDetailResponse(
    int Id,
    string OrderNumber,
    string? CustomerReference,
    DateTimeOffset CreatedAt,
    IReadOnlyDictionary<string, int> StatusCounts,
    IReadOnlyList<OrderBearingResponse> Bearings);

// Ett lager i ordern. Outcome är null tills beslutet är fattat. Unannounced är ett lager som inte stod på ordern
// men låg i paketet (UC-2 3b).
public sealed record OrderBearingResponse(
    int Id,
    string SerialNumber,
    string BearingTypeName,
    string Size,
    string Status,
    string? Outcome,
    bool Unannounced);