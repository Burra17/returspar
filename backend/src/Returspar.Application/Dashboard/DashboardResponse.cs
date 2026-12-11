namespace Returspar.Application.Dashboard;

// Vy 6 Översikt: centrumchefens tal. US-3.2–3.4 lägger till sina fält här.
public sealed record DashboardResponse(LeadTimeResponse LeadTime);

// US-3.1: ledtiderna för de senaste PeriodDays dagarna. ToDecision är från Mottagen till beslut (huvudmåttet),
// ToReturned från Mottagen till Skickad tillbaka (andrahandsmåttet, svar 9).
public sealed record LeadTimeResponse(int PeriodDays, MedianResponse ToDecision, MedianResponse ToReturned);

// MedianDays är null när Count är för litet ("För lite data").
public sealed record MedianResponse(double? MedianDays, int Count);