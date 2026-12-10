namespace Returspar.Domain.Bearings;

// Ett lager i en returorder. Spåras för sig genom hela flödet.
public class Bearing
{
    private Bearing()
    {
    }

    public int Id { get; private set; }
    public int ReturnOrderId { get; private set; }
    public int BearingTypeId { get; private set; }
    public string Size { get; private set; } = null!;
    public string SerialNumber { get; private set; } = null!;
    public BearingStatus Status { get; private set; }
}
