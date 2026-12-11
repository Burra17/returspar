namespace Returspar.Application.Dashboard;

// Mätvärde 2 (docs/06): andelen ordrar som kunden har följt i appen, i stället för att ringa. En order räknas
// när den har ett lager som tagits emot under perioden, och följs när kunden har öppnat ordern eller något av
// dess lager efter att det första lagret togs emot. Innan dess fanns inget att fråga om.
public static class FollowedInApp
{
    // Samma period och tröskel som ledtiden, men ett eget beslut: ändras ledtidens följer inte den här med.
    public const int PeriodDays = 30;

    // Med färre ordrar säger andelen för lite för att visas.
    public const int MinimumCount = 3;

    // Andelen i procent, null under MinimumCount ordrar.
    public static double? Percent(int followed, int orders) =>
        orders < MinimumCount ? null : 100.0 * followed / orders;
}