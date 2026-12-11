namespace Returspar.Application.Dashboard;

// US-3.1: regeln för medianledtiden, skild från frågan så att den kan testas för sig.
public static class LeadTime
{
    // Med färre lager säger medianen för lite för att visas (UC-5 2b).
    public const int MinimumCount = 3;

    // Medianen i kalenderdagar med decimaler. Vid ett jämnt antal är det medelvärdet av de två mittersta.
    // Null när det finns färre än MinimumCount tider.
    public static double? MedianDays(IReadOnlyCollection<TimeSpan> durations) =>
        throw new NotImplementedException();
}