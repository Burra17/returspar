namespace Returspar.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

// Access token (15 minuter) och refresh token (byts vid varje förnyelse, kedjan lever högst 7 dagar).
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, string RefreshToken);

// CustomerName visas i headern (#87). Null för tekniker och centrumchef, som inte hör till något kundföretag.
public sealed record CurrentUserResponse(string Id, string Email, string Role, int? CustomerId, string? CustomerName);

// Det API:t behöver för inloggning. Identity och JWT ligger bakom gränssnittet, i Infrastructure.
public interface IAuthService
{
    // Null när e-post eller lösenord är fel. Anroparen får inte veta vilket av dem.
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    // Null när refresh token är okänd, utgången, återkallad eller redan använd.
    Task<LoginResponse?> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken);

    // Återkallar kedjan som refresh token hör till. Gör ingenting för en okänd token.
    Task LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken);

    Task<CurrentUserResponse?> GetCurrentUserAsync(string userId, CancellationToken cancellationToken);
}
