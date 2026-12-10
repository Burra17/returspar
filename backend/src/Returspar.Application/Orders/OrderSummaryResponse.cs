namespace Returspar.Application.Orders;

// US-1.2: en rad i kundens orderlista. StatusCounts har statusens namn som nyckel, till exempel "Registered": 2.
public sealed record OrderSummaryResponse(
    int Id,
    string OrderNumber,
    string? CustomerReference,
    DateTimeOffset CreatedAt,
    int BearingCount,
    IReadOnlyDictionary<string, int> StatusCounts);
