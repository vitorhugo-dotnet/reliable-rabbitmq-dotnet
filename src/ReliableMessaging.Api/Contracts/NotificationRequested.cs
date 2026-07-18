namespace ReliableMessaging.Api.Contracts;

public sealed record NotificationRequested(
    Guid MessageId,
    Guid CorrelationId,
    string Destination,
    string Content);
