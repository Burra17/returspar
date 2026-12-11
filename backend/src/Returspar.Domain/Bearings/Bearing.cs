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

    // Lagret låg i paketet men stod inte på ordern (UC-2 3b). Kunden ser markeringen men inte kommentaren (US-1.3).
    public bool Unannounced { get; private set; }

    // Teknikern som startade inspektionen (US-2.4, UC-3 steg 2). Bara ägaren får fatta beslut om lagret.
    public string? OwnerId { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }

    public IReadOnlyList<StatusChange> StatusChanges => _statusChanges;
    public IReadOnlyList<Decision> Decisions => _decisions;
    public Decision? CurrentDecision => _decisions.SingleOrDefault(d => d.IsCurrent);

    // Ägaren sparar sitt beslut om ett mottaget lager (US-2.2, UC-3 steg 3–5). Lagret blir Inspekterat.
    public void Decide(NewDecision decision, string technicianId, DateTimeOffset now)
    {
        EnsureCanDecide(technicianId);
        _decisions.Add(Decision.Create(decision, technicianId, now));
        ChangeStatus(BearingStatus.Inspected, technicianId, now);
    }

    // Ägaren kontrolleras före statusen: en kollegas lager ger 403 även när det redan har ett beslut (MB-3).
    // Servicen anropar den före valideringen, så att en kollega aldrig får 400 för ett lager hen inte äger.
    // Ett lager med beslut ger 409. Att ändra beslutet kommer med US-2.3.
    public void EnsureCanDecide(string technicianId)
    {
        RequireOwner(technicianId);
        RequireStatus(BearingStatus.Received);
    }

    // Bara den som startade lagret får arbeta med det (MB-3). Servicen anropar den före valideringen, så att
    // en kollega får 403 och inte 400, oavsett vad anropet innehåller.
    public void RequireOwner(string technicianId)
    {
        if (OwnerId is null)
        {
            throw new NotOwnerException("Starta inspektionen först.");
        }

        RejectOtherOwner(technicianId);
    }

    // Ägaren flyttar lagret till nästa steg efter beslutet (US-2.6, UC-3 steg 6). Beslutet avgör vägen:
    // Renovera och Reparera går via Under arbete till Skickad tillbaka, Skrota direkt till Skrotad.
    // Ägaren kontrolleras först, som vid beslutet (MB-3). Ett steg utanför flödet ger 409 och ändrar inget.
    public void MoveTo(BearingStatus next, string technicianId, DateTimeOffset now)
    {
        RequireOwner(technicianId);

        if (!CanMoveTo(next))
        {
            throw new InvalidStatusTransitionException($"Lagret {SerialNumber} kan inte gå från {Status} till {next}.");
        }

        ChangeStatus(next, technicianId, now);
    }

    // Under arbete till Skrotad kräver att beslutet kan ändras till Skrota, vilket kommer med US-2.3.
    private bool CanMoveTo(BearingStatus next) => (Status, next, CurrentDecision?.Outcome) switch
    {
        (BearingStatus.Inspected, BearingStatus.InProgress, DecisionOutcome.Refurbish or DecisionOutcome.Repair) => true,
        (BearingStatus.Inspected, BearingStatus.Scrapped, DecisionOutcome.Scrap) => true,
        (BearingStatus.InProgress, BearingStatus.ReturnedToCustomer, _) => true,
        _ => false,
    };

    // Teknikern tar ett mottaget lager från kön. Statusen ändras inte: lagret är fortfarande Mottaget tills
    // beslutet är fattat. Samma tekniker kan starta igen (Fortsätt), men inte ta en kollegas lager. Här
    // kontrolleras statusen först: ett lager som har gått vidare i flödet kan ingen starta (409).
    public void Start(string technicianId, DateTimeOffset now)
    {
        RequireStatus(BearingStatus.Received);
        RejectOtherOwner(technicianId);

        if (OwnerId is null)
        {
            OwnerId = technicianId;
            StartedAt = now;
        }
    }

    // Ett lager som kunden anmäler i en order. Det börjar alltid som Registrerad (statusflödet i docs/06).
    internal static Bearing Register(
        int bearingTypeId, string size, string serialNumber, string registeredById, DateTimeOffset now)
    {
        var bearing = Create(bearingTypeId, size, serialNumber);
        bearing.EnterFlow(BearingStatus.Registered, registeredById, now);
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
        bearing.Unannounced = true;
        bearing.ReceivedAt = now;
        bearing.EnterFlow(BearingStatus.Received, receivedById, now);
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

    // Servicen byter meddelandet mot kollegans e-post, så att teknikern vet vem hen ska fråga.
    private void RejectOtherOwner(string technicianId)
    {
        if (OwnerId is not null && OwnerId != technicianId)
        {
            throw new NotOwnerException("Lagret ägs av en annan tekniker.");
        }
    }

    private void RequireStatus(BearingStatus expected)
    {
        if (Status != expected)
        {
            throw new InvalidStatusTransitionException($"Lagret {SerialNumber} har redan status {Status}.");
        }
    }

    // Lagrets första status. Bara här är FromStatus null.
    private void EnterFlow(BearingStatus first, string changedById, DateTimeOffset now)
    {
        _statusChanges.Add(new StatusChange(null, first, changedById, now));
        Status = first;
    }

    // Varje ändring sparas i historiken. Från-statusen tas från lagret och inte från historiken, som ofta
    // inte är inläst från databasen.
    private void ChangeStatus(BearingStatus to, string changedById, DateTimeOffset now)
    {
        _statusChanges.Add(new StatusChange(Status, to, changedById, now));
        Status = to;
    }
}
