using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Bearings;

public static class BearingTypeChecks
{
    // En lagertyp som inte finns kan bara kontrolleras mot databasen. Ett fel per rad, till exempel
    // Bearings[1].BearingTypeId, så att felet visas vid rätt rad (US-1.1 och US-2.1).
    public static async Task<List<ValidationFailure>> UnknownBearingTypeFailuresAsync(
        this RetursparDbContext db, IReadOnlyList<int> bearingTypeIds, string listName, CancellationToken cancellationToken)
    {
        var requested = bearingTypeIds.Distinct().ToList();
        var known = await db.BearingTypes
            .Where(t => requested.Contains(t.Id))
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);
        return bearingTypeIds
            .Select((id, index) => (id, index))
            .Where(row => !known.Contains(row.id))
            .Select(row => new ValidationFailure(
                $"{listName}[{row.index}].BearingTypeId", BearingRowRules.UnknownBearingTypeMessage))
            .ToList();
    }
}
