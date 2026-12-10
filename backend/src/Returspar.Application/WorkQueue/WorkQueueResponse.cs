namespace Returspar.Application.WorkQueue;

// US-2.4: teknikerns kö. Mina påbörjade överst, sedan lagren som ingen har tagit, äldst mottagna först.
// US-2.6: InProgress är mina lager med beslut som inte är avslutade, de som stått längst i sitt steg först.
public sealed record WorkQueueResponse(
    IReadOnlyList<QueueCard> Mine,
    IReadOnlyList<QueueCard> Waiting,
    IReadOnlyList<WorkCard> InProgress);

// Ett kort i kön. DaysWaiting är hela dygn sedan lagret togs emot, räknat på servern.
public sealed record QueueCard(
    int BearingId,
    string SerialNumber,
    string BearingTypeName,
    string CustomerName,
    string OrderNumber,
    DateTimeOffset ReceivedAt,
    int DaysWaiting,
    DateTimeOffset? StartedAt);

// Ett lager efter beslutet. DaysInStatus är hela dygn sedan senaste steget, räknat på servern.
public sealed record WorkCard(
    int BearingId,
    string SerialNumber,
    string BearingTypeName,
    string CustomerName,
    string OrderNumber,
    string Status,
    DateTimeOffset StatusChangedAt,
    int DaysInStatus);