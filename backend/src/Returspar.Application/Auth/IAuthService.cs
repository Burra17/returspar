namespace Returspar.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);

public sealed record CurrentUserResponse(string Id, string Email, string Role, int? CustomerId);

// Det API:t behöver för inloggning. Identity och JWT ligger bakom gränssnittet, i Infrastructure.
public interface IAuthService
{
    // Null när e-post eller lösenord är fel. Anroparen får inte veta vilket av dem.
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<CurrentUserResponse?> GetCurrentUserAsync(string userId, CancellationToken cancellationToken);
}
