namespace Returspar.Application.SavedSteel;

public interface ISavedSteelService
{
    Task<IReadOnlyList<SavedSteelResponse>> GetAsync(CancellationToken cancellationToken);
}