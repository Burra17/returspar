namespace Returspar.Application.Dashboard;

// US-3.1: regeln för medianledtiden, skild från frågan så att den kan testas för sig.
public static class LeadTime
{
    // Kundens fråga gäller de senaste 30 dagarna (docs/06, mätvärde 1). En annan period kommer när en story
    // behöver den (UC-5 2a).
    public const int PeriodDays = 30;

    // Med färre lager säger medianen för lite för att visas (UC-5 2b).
    public const int MinimumCount = 3;

    // Medianen i kalenderdagar med decimaler. Vid ett jämnt antal är det medelvärdet av de två mittersta.
    // Null när det finns färre än MinimumCount tider.
    public static double? MedianDays(IReadOnlyCollection<TimeSpan> durations)
    {
        if (durations.Count < MinimumCount)
        {
            return null;
        }

        var days = durations.Select(d => d.TotalDays).Order().ToArray();
        var middle = days.Length / 2;
        return days.Length % 2 == 1 ? days[middle] : (days[middle - 1] + days[middle]) / 2;
    }
}