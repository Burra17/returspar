namespace Returspar.Application.Dashboard;

// Vy 6 Översikt: centrumchefens tal. US-3.2 och US-3.4 lägger till sina fält här.
public sealed record DashboardResponse(LeadTimeResponse LeadTime, FollowedInAppResponse FollowedInApp);

// US-3.1: ledtiderna för de senaste PeriodDays dagarna. ToDecision är från Mottagen till beslut (huvudmåttet),
// ToReturned från Mottagen till Skickad tillbaka (andrahandsmåttet, svar 9).
public sealed record LeadTimeResponse(int PeriodDays, MedianResponse ToDecision, MedianResponse ToReturned);

// MedianDays är null när Count är för litet ("För lite data").
public sealed record MedianResponse(double? MedianDays, int Count);

// Mätvärde 2: hur många av periodens ordrar kunden har öppnat i appen. Percent är null när Orders är för litet.
public sealed record FollowedInAppResponse(int PeriodDays, double? Percent, int Followed, int Orders);
