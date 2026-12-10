using FluentValidation;

namespace Returspar.Application.Bearings;

// Texter och kontroller för lagerrader som behöver hela listan eller databasen.
public static class BearingRowRules
{
    public const string DuplicateSerialNumberMessage = "Serienumret finns redan i ordern.";
    public const string UnknownBearingTypeMessage = "Välj en lagertyp i listan.";

    // Samma serienummer två gånger i listan: felet hamnar på den senare raden, till exempel
    // Bearings[2].SerialNumber, så att det syns vilken rad som ska ändras. Mellanslag och stora eller små
    // bokstäver räknas inte, precis som i domänen.
    public static void AddDuplicateSerialNumberFailures<TRoot>(
        this ValidationContext<TRoot> context, IReadOnlyList<IBearingRow?>? rows, string listName)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < (rows?.Count ?? 0); i++)
        {
            var serial = rows![i]?.SerialNumber?.Trim();
            if (!string.IsNullOrEmpty(serial) && !seen.Add(serial))
            {
                context.AddFailure($"{listName}[{i}].SerialNumber", DuplicateSerialNumberMessage);
            }
        }
    }
}
