using Returspar.Domain.Bearings;
using Returspar.Domain.Common;

namespace Returspar.Domain.Orders;

// Ett lager som kunden vill skicka in, innan det blir en del av ordern.
public sealed record NewBearing(int BearingTypeId, string Size, string SerialNumber);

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
    public IReadOnlyList<Bearing> Bearings => _bearings;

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
            var registered = Bearing.Register(bearing.BearingTypeId, bearing.Size, bearing.SerialNumber);
            if (!serialNumbers.Add(registered.SerialNumber))
            {
                throw new DomainRuleException($"Serienumret {registered.SerialNumber} finns redan i ordern.");
            }

            order._bearings.Add(registered);
        }

        return order;
    }
}
