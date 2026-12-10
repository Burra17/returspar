using Returspar.Domain.Common;

namespace Returspar.Domain.Bearings;

// Ett lager i en returorder. Spåras för sig genom hela flödet.
public class Bearing
{
    // Samma gränser i valideringen och i databasen.
    public const int SizeMaxLength = 50;
    public const int SerialNumberMaxLength = 50;
    public const int ReceiptCommentMaxLength = 500;

    private readonly List<StatusChange> _statusChanges = [];
    private readonly List<Decision> _decisions = [];

    private Bearing()
    {
    }

    public int Id { get; private set; }
    public int ReturnOrderId { get; private set; }
    public int BearingTypeId { get; private set; }
    public string Size { get; private set; } = null!;
    public string SerialNumber { get; private set; } = null!;
    public BearingStatus Status { get; private set; }

    // När lagret togs emot på centret (US-2.1). Null för lager som inte har kommit, eller saknas.
    public DateTimeOffset? ReceivedAt { get; private set; }

    // Teknikerns kommentar för ett lager som inte stod på ordern (UC-2 3b).
    public string? ReceiptComment { get; private set; }

    // Teknikern som startade inspektionen (US-2.4, UC-3 steg 2). Bara ägaren får fatta beslut om lagret.
    public string? OwnerId { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }

    public IReadOnlyList<StatusChange> StatusChanges => _statusChanges;
    public IReadOnlyList<Decision> Decisions => _decisions;
    public Decision? CurrentDecision => _decisions.SingleOrDefault(d => d.IsCurrent);

    // Ägaren sparar sitt beslut om ett mottaget lager (US-2.2, UC-3 steg 3–5). Lagret blir Inspekterat.
    public void Decide(NewDecision decision, string technicianId, DateTimeOffset now) =>
        throw new NotImplementedException();

    // Teknikern tar ett mottaget lager från kön. Statusen ändras inte: lagret är fortfarande Mottaget tills
    // beslutet är fattat. Samma tekniker kan starta igen (Fortsätt), men inte ta en kollegas lager.
    public void Start(string technicianId, DateTimeOffset now)
    {
        RequireStatus(BearingStatus.Received);

        if (OwnerId == technicianId)
        {
            return;
        }

        if (OwnerId is not null)
        {
            throw new NotOwnerException("Lagret ägs av en annan tekniker.");
        }

        OwnerId = technicianId;
        StartedAt = now;
    }

    // Ett lager som kunden anmäler i en order. Det börjar alltid som Registrerad (statusflödet i docs/06).
    internal static Bearing Register(
        int bearingTypeId, string size, string serialNumber, string registeredById, DateTimeOffset now)
    {
        var bearing = Create(bearingTypeId, size, serialNumber);
        bearing.ChangeStatus(BearingStatus.Registered, registeredById, now);
        return bearing;
    }

    // Ett lager i paketet som inte stod på ordern (UC-2 3b). Det kommer in i flödet som Mottagen direkt.
    internal static Bearing RegisterUnexpected(
        int bearingTypeId, string size, string serialNumber, string comment, string receivedById, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            throw new DomainRuleException("Skriv varför lagret finns med.");
        }

        var bearing = Create(bearingTypeId, size, serialNumber);
        bearing.ReceiptComment = comment.Trim();
        bearing.ReceivedAt = now;
        bearing.ChangeStatus(BearingStatus.Received, receivedById, now);
        return bearing;
    }

    // Teknikern bockade av lagret när paketet öppnades.
    internal void Receive(string receivedById, DateTimeOffset now)
    {
        RequireStatus(BearingStatus.Registered);
        ReceivedAt = now;
        ChangeStatus(BearingStatus.Received, receivedById, now);
    }

    // Lagret fanns inte i paketet (UC-2 3a).
    internal void MarkMissing(string changedById, DateTimeOffset now)
    {
        RequireStatus(BearingStatus.Registered);
        ChangeStatus(BearingStatus.Missing, changedById, now);
    }

    private static Bearing Create(int bearingTypeId, string size, string serialNumber)
    {
        if (bearingTypeId <= 0)
        {
            throw new DomainRuleException("Välj lagertyp.");
        }

        if (string.IsNullOrWhiteSpace(size))
        {
            throw new DomainRuleException("Ange storlek.");
        }

        if (string.IsNullOrWhiteSpace(serialNumber))
        {
            throw new DomainRuleException("Ange serienummer.");
        }

        return new Bearing { BearingTypeId = bearingTypeId, Size = size.Trim(), SerialNumber = serialNumber.Trim() };
    }

    private void RequireStatus(BearingStatus expected)
    {
        if (Status != expected)
        {
            throw new InvalidStatusTransitionException($"Lagret {SerialNumber} har redan status {Status}.");
        }
    }

    // Varje ändring sparas i historiken, även lagrets första status (FromStatus är då null).
    private void ChangeStatus(BearingStatus to, string changedById, DateTimeOffset now)
    {
        _statusChanges.Add(new StatusChange(_statusChanges.Count == 0 ? null : Status, to, changedById, now));
        Status = to;
    }
}
