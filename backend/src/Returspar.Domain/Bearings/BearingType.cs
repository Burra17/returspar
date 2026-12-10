namespace Returspar.Domain.Bearings;

// Lagertyp, till exempel 6205. Vikten används för materialbesparingen (US-3.3, svar 8).
public class BearingType
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal WeightKg { get; set; }
}
