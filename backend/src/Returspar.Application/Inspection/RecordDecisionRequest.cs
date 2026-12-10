using Returspar.Domain.Bearings;

namespace Returspar.Application.Inspection;

// US-2.2: teknikerns beslut. Nullbara fält, så att ett fält som saknas blir ett valideringsfel vid fältet och
// inte ett fel i JSON. Status, ägare och tidpunkt tas aldrig från anropet (MB-5).
public sealed record RecordDecisionRequest(
    int? DamageClass,
    DecisionOutcome? Outcome,
    IReadOnlyList<DamageType>? DamageTypes,
    string? DeviationReason,
    string? CustomerComment,
    string? InternalComment)
{
    // Efter valideringen, som har kontrollerat att skadeklass och beslut finns.
    public NewDecision ToNewDecision() => new(DamageClass!.Value, Outcome!.Value, DamageTypes ?? [],
        DeviationReason, CustomerComment, InternalComment);
}
