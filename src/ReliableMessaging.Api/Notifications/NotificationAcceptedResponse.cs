namespace ReliableMessaging.Api.Notifications;

public sealed record NotificationAcceptedResponse(Guid MessageId, Guid CorrelationId);
