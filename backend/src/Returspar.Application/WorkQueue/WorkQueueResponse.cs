namespace Returspar.Application.WorkQueue;

// US-2.4: teknikerns kö. Mina påbörjade överst, sedan lagren som ingen har tagit, äldst mottagna först.
public sealed record WorkQueueResponse(IReadOnlyList<QueueCard> Mine, IReadOnlyList<QueueCard> Waiting);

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
