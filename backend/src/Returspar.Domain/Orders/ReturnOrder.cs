using Returspar.Domain.Bearings;
using Returspar.Domain.Common;

namespace Returspar.Domain.Orders;

// Ett lager som kunden vill skicka in, innan det blir en del av ordern.
public sealed record NewBearing(int BearingTypeId, string Size, string SerialNumber);

// Ett lager i paketet som inte stod på ordern (UC-2 3b). Kommentaren förklarar för kunden varför det finns med.
public sealed record UnexpectedBearing(int BearingTypeId, string Size, string SerialNumber, string Comment);

// En returorder från en kund, med ett eller flera lager.
public class ReturnOrder
{
    // Samma gränser i valideringen och i databasen.
    public const int ContactPersonMaxLength = 100;
    public const int CustomerReferenceMaxLength = 50;

    private readonly List<Bearing> _bearings = [];

    private ReturnOrder()
    {
    }

    public int Id { get; private set; }

    // Sätts av databasen när ordern sparas (RO-1001, RO-1002 ...).
    public string OrderNumber { get; private set; } = null!;
    public int CustomerId { get; private set; }
    public string CreatedById { get; private set; } = null!;
    public string ContactPerson { get; private set; } = null!;
    public string? CustomerReference { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // När och av vem paketet togs emot på centret (US-2.1). En order tas emot en gång.
    public DateTimeOffset? ReceivedAt { get; private set; }
    public string? ReceivedById { get; private set; }

    public IReadOnlyList<Bearing> Bearings => _bearings;

    // En order tas emot en gång. Servicen frågar först, så att en mottagen order ger 409 före andra fel.
    public void EnsureCanBeReceived()
    {
        if (ReceivedAt is not null)
        {
            throw new InvalidStatusTransitionException("Ordern är redan mottagen.");
        }
    }

    // US-2.1: avbockade lager blir Mottagen, resten Saknas, och lager som inte stod på ordern läggs till
    // som Mottagen. Varje ändring sparas i lagrets historik.
    public void Receive(
        IReadOnlyCollection<Bearing> receivedBearings,
        IReadOnlyCollection<UnexpectedBearing> unexpectedBearings,
        string receivedById,
        DateTimeOffset now)
    {
        EnsureCanBeReceived();

        if (receivedBearings.Any(b => !_bearings.Contains(b)))
        {
            throw new DomainRuleException("Ett avbockat lager hör inte till ordern.");
        }

        // Allt kontrolleras innan något ändras, så att ett fel inte lämnar ordern halvt mottagen.
        var serialNumbers = new HashSet<string>(_bearings.Select(b => b.SerialNumber), StringComparer.OrdinalIgnoreCase);
        var unexpected = unexpectedBearings
            .Select(u => Bearing.RegisterUnexpected(u.BearingTypeId, u.Size, u.SerialNumber, u.Comment, receivedById, now))
            .ToList();
        foreach (var bearing in unexpected.Where(b => !serialNumbers.Add(b.SerialNumber)))
        {
            throw new DomainRuleException($"Serienumret {bearing.SerialNumber} finns redan i ordern.");
        }

        foreach (var bearing in _bearings)
        {
            if (receivedBearings.Contains(bearing))
            {
                bearing.Receive(receivedById, now);
            }
            else
            {
                bearing.MarkMissing(receivedById, now);
            }
        }

        _bearings.AddRange(unexpected);
        ReceivedAt = now;
        ReceivedById = receivedById;
    }

    // US-1.1. Företaget kommer från inloggningen och alla lager börjar som Registrerad (MB-5),
    // så inget i anropet kan välja ett annat företag eller en annan status.
    public static ReturnOrder Create(
        int customerId,
        string createdById,
        string contactPerson,
        string? customerReference,
        IReadOnlyCollection<NewBearing> bearings,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(contactPerson))
        {
            throw new DomainRuleException("Ange kontaktperson.");
        }

        if (bearings.Count == 0)
        {
            throw new DomainRuleException("Lägg till minst ett lager.");
        }

        var order = new ReturnOrder
        {
            CustomerId = customerId,
            CreatedById = createdById,
            ContactPerson = contactPerson.Trim(),
            CustomerReference = string.IsNullOrWhiteSpace(customerReference) ? null : customerReference.Trim(),
            CreatedAt = now,
        };

        // Mellanslag och stora eller små bokstäver gör inte serienumret till ett annat.
        var serialNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var bearing in bearings)
        {
            var registered = Bearing.Register(bearing.BearingTypeId, bearing.Size, bearing.SerialNumber, createdById, now);
            if (!serialNumbers.Add(registered.SerialNumber))
            {
                throw new DomainRuleException($"Serienumret {registered.SerialNumber} finns redan i ordern.");
            }

            order._bearings.Add(registered);
        }

        return order;
    }
}
