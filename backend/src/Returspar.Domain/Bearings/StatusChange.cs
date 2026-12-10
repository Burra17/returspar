namespace Returspar.Domain.Bearings;

// En ändring av lagrets status: från, till, vem och när. Tidslinjen för kunden (US-1.4) och ledtiden för
// centrumchefen (US-3.1) räknas från de här raderna. Raderna ändras aldrig och tas aldrig bort.
public class StatusChange
{
    private StatusChange()
    {
    }

    internal StatusChange(BearingStatus? fromStatus, BearingStatus toStatus, string changedById, DateTimeOffset changedAt)
    {
        FromStatus = fromStatus;
        ToStatus = toStatus;
        ChangedById = changedById;
        ChangedAt = changedAt;
    }

    public int Id { get; private set; }
    public int BearingId { get; private set; }

    // Null när lagret kommer in i flödet: registrerat av kunden eller ett lager som inte stod på ordern.
    public BearingStatus? FromStatus { get; private set; }
    public BearingStatus ToStatus { get; private set; }
    public string ChangedById { get; private set; } = null!;
    public DateTimeOffset ChangedAt { get; private set; }
}
