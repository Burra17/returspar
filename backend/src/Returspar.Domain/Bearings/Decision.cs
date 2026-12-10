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
    public static DecisionOutcome SuggestedOutcome(int damageClass) => throw new NotImplementedException();
}
