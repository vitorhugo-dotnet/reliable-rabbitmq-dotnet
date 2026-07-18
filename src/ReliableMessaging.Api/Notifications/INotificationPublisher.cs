using ReliableMessaging.Api.Contracts;

namespace ReliableMessaging.Api.Notifications;

public interface INotificationPublisher
{
    Task<NotificationAcceptedResponse> PublishAsync(
        CreateNotificationRequest request,
        CancellationToken cancellationToken);

    Task PublishAsync(NotificationRequested notification, CancellationToken cancellationToken);
}
