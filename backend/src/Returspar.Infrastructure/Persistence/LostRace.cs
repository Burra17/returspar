using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Returspar.Infrastructure.Persistence;

internal static class LostRace
{
    // Någon annan hann spara samma sak först. Versionen (xmin) säger det, men om sparningen också lägger till en
    // rad med ett unikt index kan indexet slå till innan versionen kontrolleras. Båda betyder samma sak: 409.
    public static bool Is(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException
        || exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
