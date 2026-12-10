using Returspar.Application.Bearings;

namespace Returspar.Application.Receiving;

// US-2.1. Fälten är nullbara så att valideringen, och inte modellbindningen, säger vad som saknas.
// Teknikern och tidpunkten finns inte här: de kommer från inloggningen och klockan.
public sealed record ReceiveOrderRequest(
    IReadOnlyList<int>? ReceivedBearingIds,
    IReadOnlyList<ExtraBearingRequest?>? ExtraBearings);

// Ett lager i paketet som inte stod på ordern (UC-2 3b).
public sealed record ExtraBearingRequest(int BearingTypeId, string? Size, string? SerialNumber, string? Comment)
    : IBearingRow;
