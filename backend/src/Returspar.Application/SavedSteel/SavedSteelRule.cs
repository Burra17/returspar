namespace Returspar.Application.SavedSteel;

// US-3.3: regeln för materialbesparingen (docs/06, domänreglerna). Ett renoverat lager sparar 70 % av stålet
// i ett nytt lager av samma typ (svar 8).
public static class SavedSteelRule
{
    public const decimal Share = 0.7m;

    // Kunden och chefen ser de senaste tolv månaderna.
    public const int Months = 12;

    public static decimal KgFor(decimal weightKg) => throw new NotImplementedException();
}