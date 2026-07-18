namespace ReliableMessaging.Api.Errors;

public sealed record ReplayReservation(
    Guid OriginalMessageId,
    Guid ReplayMessageId,
    bool AlreadyReplayed,
    string Payload,
    Guid CorrelationId);
