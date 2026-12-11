using Returspar.Application.SavedSteel;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.SavedSteel;

public sealed class SavedSteelService(RetursparDbContext db, TimeProvider time) : ISavedSteelService
{
    public Task<IReadOnlyList<SavedSteelResponse>> GetAsync(CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}