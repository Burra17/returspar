using Returspar.Domain.Bearings;

namespace Returspar.Application.Inspection;

// Vy 8 Inspektion: lagret som teknikern ser det. Teknikerns version, med ägaren och den interna kommentaren.
// Kundens version (US-1.4) blir ett eget svar utan de fälten (MB-2).
public sealed record InspectionResponse(
    int Id,
    string SerialNumber,
    string Size,
    string BearingTypeName,
    string CustomerName,
    string OrderNumber,
    string Status,
    DateTimeOffset? ReceivedAt,
    DateTimeOffset? StartedAt,
    string? OwnerEmail,
    string? ReceiptComment,
    DecisionResponse? CurrentDecision);

public sealed record DecisionResponse(
    int Id,
    int DamageClass,
    DecisionOutcome Outcome,
    IReadOnlyList<DamageType> DamageTypes,
    string? DeviationReason,
    string? CustomerComment,
    string? InternalComment,
    DateTimeOffset DecidedAt);
