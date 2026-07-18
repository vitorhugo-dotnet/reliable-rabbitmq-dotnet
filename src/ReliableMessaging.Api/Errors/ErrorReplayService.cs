using System.Text.Json;
using ReliableMessaging.Api.Contracts;
using ReliableMessaging.Api.Notifications;

namespace ReliableMessaging.Api.Errors;

public sealed class ErrorReplayService(
    IErrorCatalog catalog,
    INotificationPublisher publisher)
{
    public async Task<ReplayResponse?> ReplayAsync(
        Guid originalMessageId,
        CancellationToken cancellationToken)
    {
        var reservation = await catalog.ReserveReplayAsync(
            originalMessageId,
            Guid.NewGuid(),
            cancellationToken);
        if (reservation is null)
        {
            return null;
        }

        if (!reservation.AlreadyReplayed)
        {
            var original = JsonSerializer.Deserialize<NotificationRequested>(reservation.Payload)
                ?? throw new NotificationValidationException("Stored notification payload is invalid.");
            var replay = original with
            {
                MessageId = reservation.ReplayMessageId,
                CorrelationId = reservation.CorrelationId
            };
            await publisher.PublishAsync(replay, cancellationToken);
        }

        return new ReplayResponse(
            reservation.OriginalMessageId,
            reservation.ReplayMessageId,
            reservation.AlreadyReplayed);
    }
}
