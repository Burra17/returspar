using Microsoft.EntityFrameworkCore;
using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Bearings;

// Det som arbetskön och inspektionen gör på samma sätt.
internal static class BearingQueries
{
    // Lagren går via ordrarna, så att orderns filter (företaget, MB-1) gäller även här.
    public static IQueryable<Bearing> Bearings(this RetursparDbContext db) =>
        db.ReturnOrders.SelectMany(o => o.Bearings);

    // Domänen vet bara att en kollega äger lagret. Teknikern ser vem, så att hen kan fråga kollegan
    // (UC-3 2b, MB-3). E-post krävs för alla konton.
    public static async Task<NotOwnerException> OwnedByAsync(
        this RetursparDbContext db, string ownerId, CancellationToken cancellationToken)
    {
        var email = await db.Users.Where(u => u.Id == ownerId).Select(u => u.Email).SingleAsync(cancellationToken);
        return new NotOwnerException($"Lagret ägs av {email}.");
    }
}
