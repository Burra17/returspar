using Microsoft.EntityFrameworkCore;
using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure.Bearings;

// Frågor om lagren som flera tjänster delar: arbetskön, inspektionen, ordrarna och översikten.
internal static class BearingQueries
{
    // Lagren går via ordrarna, så att orderns filter (företaget, MB-1) gäller även här.
    public static IQueryable<Bearing> Bearings(this RetursparDbContext db) =>
        db.ReturnOrders.SelectMany(o => o.Bearings);

    // När varje lager fick sin nuvarande status (US-2.6), från historiken. Joinas på lagrets id.
    public static IQueryable<LatestStatusChange> LatestStatusChanges(this RetursparDbContext db) =>
        db.Set<StatusChange>()
            .GroupBy(c => c.BearingId)
            .Select(g => new LatestStatusChange { BearingId = g.Key, ChangedAt = g.Max(c => c.ChangedAt) });

    // Domänen vet bara att en kollega äger lagret. Teknikern ser vem, så att hen kan fråga kollegan
    // (UC-3 2b, MB-3). E-post krävs för alla konton.
    public static async Task<NotOwnerException> OwnedByAsync(
        this RetursparDbContext db, string ownerId, CancellationToken cancellationToken)
    {
        var email = await db.Users.Where(u => u.Id == ownerId).Select(u => u.Email).SingleAsync(cancellationToken);
        return new NotOwnerException($"Lagret ägs av {email}.");
    }
}

// En klass med init, inte en record med konstruktor, så att EF kan översätta den inuti en join.
internal sealed class LatestStatusChange
{
    public int BearingId { get; init; }
    public DateTimeOffset ChangedAt { get; init; }
}
