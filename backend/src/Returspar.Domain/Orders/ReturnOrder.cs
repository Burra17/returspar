using Returspar.Domain.Bearings;

namespace Returspar.Domain.Orders;

// Ett lager som kunden vill skicka in, innan det blir en del av ordern.
public sealed record NewBearing(int BearingTypeId, string Size, string SerialNumber);

// En returorder från en kund, med ett eller flera lager.
public class ReturnOrder
{
    private readonly List<Bearing> _bearings = [];

    private ReturnOrder()
    {
    }

    public int Id { get; private set; }
    public string OrderNumber { get; private set; } = null!;
    public int CustomerId { get; private set; }
    public string CreatedById { get; private set; } = null!;
    public string ContactPerson { get; private set; } = null!;
    public string? CustomerReference { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<Bearing> Bearings => _bearings;

    public static ReturnOrder Create(
        int customerId,
        string createdById,
        string contactPerson,
        string? customerReference,
        IReadOnlyCollection<NewBearing> bearings,
        DateTimeOffset now) =>
        throw new NotImplementedException();
}
