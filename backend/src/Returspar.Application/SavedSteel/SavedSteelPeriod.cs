namespace Returspar.Application.SavedSteel;

// Kunden och chefen ser innevarande månad och de elva före den. Månaderna räknas i svensk tid, där centret ligger.
public static class SavedSteelPeriod
{
    public const int Months = 12;

    public static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm");
}