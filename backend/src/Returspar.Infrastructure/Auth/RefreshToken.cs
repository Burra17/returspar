namespace Returspar.Infrastructure.Auth;

// En refresh token i databasen. Själva token sparas aldrig, bara dess hash.
// Alla tokens från samma inloggning har samma FamilyId och bildar en kedja.
public class RefreshToken
{
    public long Id { get; set; }
    public required string UserId { get; set; }
    public required string TokenHash { get; set; }
    public Guid FamilyId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Samma för hela kedjan: inloggningen + 7 dagar. Att förnya förlänger den inte.
    public DateTimeOffset ExpiresAt { get; set; }

    // När token byttes mot en ny. En token som dyker upp igen efter det är en kopia.
    public DateTimeOffset? UsedAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}
