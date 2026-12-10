namespace Returspar.Application.Bearings;

// En lagerrad i ett anrop: kundens lager i en ny order (US-1.1) eller teknikerns extra lager vid
// mottagningen (US-2.1).
public interface IBearingRow
{
    int BearingTypeId { get; }
    string? Size { get; }
    string? SerialNumber { get; }
}
