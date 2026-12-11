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
    // Kunden ser bara att beslutet har ändrats, inte det gamla beslutet eller motiveringen (MB-2). Ändringen
    // kommer med US-2.3, så än så länge är det alltid false.
    bool DecisionChanged,
    IReadOnlyList<TimelineStep> Timeline);

public sealed record CustomerDecisionResponse(
    string Outcome,
    int DamageClass,
    IReadOnlyList<string> DamageTypes,
    string? CustomerComment,
    DateTimeOffset DecidedAt);

// Ett steg i lagrets väg, äldst först. Vem som gjorde steget skickas inte (MB-2).
public sealed record TimelineStep(string Status, DateTimeOffset ChangedAt);