using Microsoft.EntityFrameworkCore;
using Returspar.Application.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Bearings;

public sealed class BearingTypeService(RetursparDbContext db) : IBearingTypeService
{
    public async Task<IReadOnlyList<BearingTypeResponse>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.BearingTypes
            .OrderBy(t => t.Name)
            .Select(t => new BearingTypeResponse(t.Id, t.Name))
            .ToListAsync(cancellationToken);
}
