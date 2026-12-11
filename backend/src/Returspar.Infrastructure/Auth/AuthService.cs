using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.Auth;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Auth;

public sealed class AuthService(UserManager<AppUser> users, TokenIssuer tokens, RefreshTokenService refreshTokens,
    RetursparDbContext db)
    : IAuthService
{
    // En hash som aldrig matchar. Okänd e-post kontrolleras mot den, så att båda vägarna tar lika lång tid.
    private static readonly string DummyHash = new PasswordHasher<AppUser>().HashPassword(new AppUser(), "ingen-anvandare");

    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(request.Email);

        // Okänd e-post och fel lösenord ger samma svar (null) efter lika lång tid,
        // så att ingen kan ta reda på vilka konton som finns.
        if (user is null)
        {
            users.PasswordHasher.VerifyHashedPassword(new AppUser(), DummyHash, request.Password);
            return null;
        }

        // MB-6: ett låst konto ger samma svar som fel lösenord. Lösenordet kontrolleras ändå, så att
        // svaret tar lika lång tid och ingen kan se att kontot finns och är låst.
        var locked = await users.IsLockedOutAsync(user);
        var passwordOk = await users.CheckPasswordAsync(user, request.Password);
        if (locked)
        {
            return null;
        }

        if (!passwordOk)
        {
            await users.AccessFailedAsync(user); // låser kontot vid det femte felet i rad
            return null;
        }

        await users.ResetAccessFailedCountAsync(user);

        var refreshToken = await refreshTokens.IssueAsync(user.Id, cancellationToken);
        return await CreateResponseAsync(user, refreshToken);
    }

    public async Task<LoginResponse?> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var rotated = await refreshTokens.RotateAsync(request.RefreshToken, cancellationToken);
        if (rotated is null)
        {
            return null;
        }

        var (userId, refreshToken) = rotated.Value;
        var user = await users.FindByIdAsync(userId);

        // Rollen läses från databasen vid varje förnyelse, så en ändrad roll gäller senast efter 15 minuter.
        return user is null ? null : await CreateResponseAsync(user, refreshToken);
    }

    public Task LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken) =>
        refreshTokens.RevokeAsync(request.RefreshToken, cancellationToken);

    private async Task<LoginResponse> CreateResponseAsync(AppUser user, string refreshToken)
    {
        var role = await GetRoleAsync(user);
        var (accessToken, expiresAt) = tokens.CreateToken(user.Id, role, user.CustomerId);
        return new LoginResponse(accessToken, expiresAt, refreshToken);
    }

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(string userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId);
        if (user is null)
        {
            return null;
        }

        var customerName = user.CustomerId is { } customerId
            ? await db.Customers.Where(c => c.Id == customerId).Select(c => c.Name).SingleOrDefaultAsync(cancellationToken)
            : null;
        return new CurrentUserResponse(user.Id, user.Email!, await GetRoleAsync(user), user.CustomerId, customerName);
    }

    // Varje användare har exakt en roll i Returspår.
    private async Task<string> GetRoleAsync(AppUser user) => (await users.GetRolesAsync(user)).Single();
}
