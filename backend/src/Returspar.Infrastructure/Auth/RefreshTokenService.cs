using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Auth;

// Utfärdar, byter och återkallar refresh tokens. Tre regler: bara hashen sparas, varje användning byter
// token mot en ny, och en redan använd token som dyker upp igen återkallar hela kedjan.
public sealed class RefreshTokenService(RetursparDbContext db, TimeProvider time)
{
    // Hur länge en kedja lever, räknat från inloggningen (US-4.2: nekas 8 dagar efter inloggning).
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    // Startar en ny kedja vid inloggning. Returnerar token i klartext, som aldrig sparas.
    public async Task<string> IssueAsync(string userId, CancellationToken cancellationToken)
    {
        var raw = Add(userId, Guid.NewGuid(), time.GetUtcNow().Add(Lifetime));
        await db.SaveChangesAsync(cancellationToken);
        return raw;
    }

    // Byter en refresh token mot en ny i samma kedja. Null för okänd, utgången, återkallad eller redan
    // använd token. Anroparen svarar 401 på samma sätt för alla, så att ingen lär sig skillnaden.
    public async Task<(string UserId, string RefreshToken)?> RotateAsync(string raw, CancellationToken cancellationToken)
    {
        var token = await FindAsync(raw, cancellationToken);
        if (token is null)
        {
            return null;
        }

        var now = time.GetUtcNow();
        if (now >= token.ExpiresAt || await IsFamilyRevokedAsync(token.FamilyId, cancellationToken))
        {
            return null;
        }

        // Markera som använd i ETT villkorat UPDATE i databasen. Kommer två anrop med samma token samtidigt
        // hinner båda läsa den som oanvänd ovan, men bara ett av dem kan ändra raden här.
        var claimed = await db.RefreshTokens
            .Where(t => t.Id == token.Id && t.UsedAt == null)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.UsedAt, now), cancellationToken);
        if (claimed == 0)
        {
            // Någon har en kopia av en token som redan bytts. Vi kan inte skilja tjuven från användaren,
            // så hela kedjan dör och båda måste logga in med lösenord igen.
            await RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
            return null;
        }

        var next = Add(token.UserId, token.FamilyId, token.ExpiresAt);
        await db.SaveChangesAsync(cancellationToken);
        return (token.UserId, next);
    }

    // US-4.3 Logga ut: återkallar kedjan som token hör till. En okänd token ignoreras.
    public async Task RevokeAsync(string raw, CancellationToken cancellationToken)
    {
        var token = await FindAsync(raw, cancellationToken);
        if (token is not null)
        {
            await RevokeFamilyAsync(token.FamilyId, time.GetUtcNow(), cancellationToken);
        }
    }

    private string Add(string userId, Guid familyId, DateTimeOffset expiresAt)
    {
        // 32 slumpade byte går inte att gissa, så en snabb hash som SHA-256 räcker här.
        // (Ett lösenord hittas på av en människa, därför behöver lösenord den långsamma PasswordHasher.)
        var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(raw),
            FamilyId = familyId,
            CreatedAt = time.GetUtcNow(),
            ExpiresAt = expiresAt,
        });
        return raw;
    }

    private Task<RefreshToken?> FindAsync(string raw, CancellationToken cancellationToken)
    {
        var hash = Hash(raw);
        return db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
    }

    // Hela kedjan räknas som återkallad om någon token i den är det. En token som skapades precis efter
    // att kedjan återkallades, av ett anrop som pågick samtidigt, blir då ändå ogiltig.
    private Task<bool> IsFamilyRevokedAsync(Guid familyId, CancellationToken cancellationToken) =>
        db.RefreshTokens.AnyAsync(t => t.FamilyId == familyId && t.RevokedAt != null, cancellationToken);

    private async Task RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.RevokedAt, now), cancellationToken);
    }

    private static string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
}
