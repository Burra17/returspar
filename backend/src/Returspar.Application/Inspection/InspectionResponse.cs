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
    // När lagret fick sin nuvarande status (US-2.6), från historiken.
    DateTimeOffset StatusChangedAt,
    DateTimeOffset? ReceivedAt,
    DateTimeOffset? StartedAt,
    // Sidan jämför med den inloggade teknikerns id och visar bara formuläret för ägaren.
    string? OwnerId,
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
    DateTimeOffset DecidedAt)
{
    public static DecisionResponse From(Decision decision) => new(decision.Id, decision.DamageClass, decision.Outcome,
        decision.DamageTypes, decision.DeviationReason, decision.CustomerComment, decision.InternalComment,
        decision.DecidedAt);
}
