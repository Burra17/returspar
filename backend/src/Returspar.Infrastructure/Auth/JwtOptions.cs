using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Returspar.Infrastructure.Auth;

// Inställningarna för access token. Key är appens viktigaste hemlighet:
// user-secrets lokalt, .env i compose och miljövariabeln Jwt__Key på Render. Aldrig i repot.
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    // HS256 kräver en nyckel på minst 256 bitar.
    public const int MinimumKeyBytes = 32;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public string Issuer { get; set; } = "returspar-api";
    public string Audience { get; set; } = "returspar-web";
    public string Key { get; set; } = "";

    // Samma nyckel signerar (TokenIssuer) och kontrollerar (JwtBearer).
    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Key));
}
