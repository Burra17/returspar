namespace Returspar.Application.Bearings;

public sealed record BearingTypeResponse(int Id, string Name);

// Lagertyperna är referensdata: listan i kundens formulär (US-1.1) och vid mottagningen (US-2.1).
public interface IBearingTypeService
{
    Task<IReadOnlyList<BearingTypeResponse>> GetAllAsync(CancellationToken cancellationToken);
}
