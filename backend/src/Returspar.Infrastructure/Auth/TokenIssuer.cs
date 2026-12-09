using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Returspar.Infrastructure.Auth;

// Skriver det signerade "passerkortet": vem du är (sub), din roll och ditt kundföretag, giltigt i 15 minuter.
public sealed class TokenIssuer(IOptions<JwtOptions> options, TimeProvider time)
{
    private readonly JwtOptions _options = options.Value;

    public (string AccessToken, DateTimeOffset ExpiresAt) CreateToken(string userId, string role, int? customerId)
    {
        var now = time.GetUtcNow();
        var expiresAt = now.Add(JwtOptions.Lifetime);

        List<Claim> claims = [new(ClaimNames.UserId, userId), new(ClaimNames.Role, role)];
        if (customerId is not null)
        {
            claims.Add(new Claim(ClaimNames.CustomerId, customerId.Value.ToString()));
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Subject = new ClaimsIdentity(claims),
            // Alla tre tiderna från samma klocka, så att tester med en falsk klocka fungerar.
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(_options.SigningKey, SecurityAlgorithms.HmacSha256),
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }
}
