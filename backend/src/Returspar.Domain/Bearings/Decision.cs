using Returspar.Domain.Common;

namespace Returspar.Domain.Bearings;

// Det teknikern skickar in när lagret är inspekterat (US-2.2).
public sealed record NewDecision(
    int DamageClass,
    DecisionOutcome Outcome,
    IReadOnlyCollection<DamageType> DamageTypes,
    string? DeviationReason,
    string? CustomerComment,
    string? InternalComment);

// Ett beslut om ett lager. Ett ändrat beslut (US-2.3) blir en ny rad, och den gamla finns kvar med
// IsCurrent = false (MB-4). Raderna tas aldrig bort.
public class Decision
{
    public const int MinDamageClass = 1;
    public const int MaxDamageClass = 4;
    public const int ReasonMaxLength = 500;
    public const int CommentMaxLength = 1000;

    private Decision()
    {
    }

    public int Id { get; private set; }
    public int BearingId { get; private set; }
    public int DamageClass { get; private set; }
    public DecisionOutcome Outcome { get; private set; }
    public List<DamageType> DamageTypes { get; private set; } = [];

    // Krävs när beslutet inte är det som skadeklassen föreslår.
    public string? DeviationReason { get; private set; }

    // Syns för kunden (US-1.4). Den interna kommentaren gör det aldrig.
    public string? CustomerComment { get; private set; }
    public string? InternalComment { get; private set; }
    public string DecidedById { get; private set; } = null!;
    public DateTimeOffset DecidedAt { get; private set; }
    public bool IsCurrent { get; private set; }

    // Kundens regel (svar 5): klass 1–2 renoveras, 3 repareras och 4 skrotas.
    public static DecisionOutcome SuggestedOutcome(int damageClass) => damageClass switch
    {
        1 or 2 => DecisionOutcome.Refurbish,
        3 => DecisionOutcome.Repair,
        4 => DecisionOutcome.Scrap,
        _ => throw new DomainRuleException("Välj skadeklass."),
    };

    // Reglerna för ett beslut i docs/06. Status och ägare kontrollerar lagret.
    internal static Decision Create(NewDecision decision, string decidedById, DateTimeOffset now)
    {
        var suggested = SuggestedOutcome(decision.DamageClass);
        var deviationReason = Clean(decision.DeviationReason);
        if (decision.Outcome != suggested && deviationReason is null)
        {
            throw new DomainRuleException("Skriv varför du avviker.");
        }

        if (decision.Outcome != DecisionOutcome.Refurbish && decision.DamageTypes.Count == 0)
        {
            throw new DomainRuleException("Välj minst en skadetyp.");
        }

        return new Decision
        {
            DamageClass = decision.DamageClass,
            Outcome = decision.Outcome,
            DamageTypes = decision.DamageTypes.Distinct().ToList(),
            DeviationReason = deviationReason,
            CustomerComment = Clean(decision.CustomerComment),
            InternalComment = Clean(decision.InternalComment),
            DecidedById = decidedById,
            DecidedAt = now,
            IsCurrent = true,
        };
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
