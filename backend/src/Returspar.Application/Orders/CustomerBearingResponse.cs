namespace Returspar.Application.Orders;

// US-1.4 Vy 4 Lagrets detaljvy: lagret som kunden ser det. Ett eget svar, skilt från teknikerns, så att
// interna fält aldrig kan hamna här (MB-2): inte ägaren, inte den interna kommentaren, inte motiveringen.
public sealed record CustomerBearingResponse(
    int Id,
    string SerialNumber,
    string BearingTypeName,
    string Size,
    string OrderNumber,
    string Status,
    CustomerDecisionResponse? Decision,
    // Sant när lagret har mer än ett beslut. Kunden ser bara att beslutet har ändrats, inte det gamla beslutet
    // eller motiveringen (MB-2). Ett beslut kan ändras först med US-2.3, som också testar visningen.
    bool DecisionChanged,
    IReadOnlyList<TimelineStepResponse> Timeline);

public sealed record CustomerDecisionResponse(
    string Outcome,
    int DamageClass,
    IReadOnlyList<string> DamageTypes,
    string? CustomerComment,
    DateTimeOffset DecidedAt);

// Ett steg i lagrets väg, äldst först. Vem som gjorde steget skickas inte (MB-2).
public sealed record TimelineStepResponse(string Status, DateTimeOffset ChangedAt);
