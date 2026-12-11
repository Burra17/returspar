namespace Returspar.Domain.Bearings;

// US-3.3: domänregeln för materialbesparingen (docs/06). Ett renoverat lager sparar 70 % av stålet i ett nytt
// lager av samma typ (svar 8). Bara det gällande beslutet räknas, så ett beslut som ändrats till Skrota ger noll.
public static class SavedSteelRule
{
    public const decimal Share = 0.7m;

    public static bool Counts(BearingStatus status, DecisionOutcome? currentOutcome) =>
        status == BearingStatus.ReturnedToCustomer && currentOutcome == DecisionOutcome.Refurbish;

    public static decimal KgFor(decimal weightKg) => Share * weightKg;
}