using MassTransit;
using ReliableMessaging.Api.Contracts;

namespace ReliableMessaging.Api.Notifications;

public sealed class NotificationPublisher(IPublishEndpoint publishEndpoint) : INotificationPublisher
{
    public async Task<NotificationAcceptedResponse> PublishAsync(
        CreateNotificationRequest request,
        CancellationToken cancellationToken)
    {
        var notification = new NotificationRequested(
            Guid.NewGuid(),
            request.CorrelationId,
            request.Destination,
            request.Content);
        await PublishAsync(notification, cancellationToken);
        return new NotificationAcceptedResponse(notification.MessageId, notification.CorrelationId);
    }

    public Task PublishAsync(NotificationRequested notification, CancellationToken cancellationToken) =>
        publishEndpoint.Publish(notification, context =>
        {
            context.MessageId = notification.MessageId;
            context.CorrelationId = notification.CorrelationId;
        }, cancellationToken);
}
