using Returspar.Domain.Common;

namespace Returspar.Domain.Bearings;

// Ett lager i en returorder. Spåras för sig genom hela flödet.
public class Bearing
{
    // Samma gränser i valideringen och i databasen.
    public const int SizeMaxLength = 50;
    public const int SerialNumberMaxLength = 50;

    private Bearing()
    {
    }

    public int Id { get; private set; }
    public int ReturnOrderId { get; private set; }
    public int BearingTypeId { get; private set; }
    public string Size { get; private set; } = null!;
    public string SerialNumber { get; private set; } = null!;
    public BearingStatus Status { get; private set; }

    // Ett lager som kunden anmäler i en order. Det börjar alltid som Registrerad (statusflödet i docs/06).
    internal static Bearing Register(int bearingTypeId, string size, string serialNumber)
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

        return new Bearing
        {
            BearingTypeId = bearingTypeId,
            Size = size.Trim(),
            SerialNumber = serialNumber.Trim(),
            Status = BearingStatus.Registered,
        };
    }
}
