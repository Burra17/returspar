namespace Returspar.Application.Dashboard;

// Mätvärde 2 (docs/06): andelen ordrar som kunden har följt i appen, i stället för att ringa. En order räknas
// när den har ett lager som tagits emot under perioden, och följs när kunden har öppnat ordern eller något av
// dess lager minst en gång.
public static class FollowedInApp
{
    // Med färre ordrar säger andelen för lite för att visas, som för ledtiden.
    public const int MinimumCount = 3;

    // Andelen i procent, null under MinimumCount ordrar.
    public static double? Percent(int followed, int orders) => throw new NotImplementedException();
}