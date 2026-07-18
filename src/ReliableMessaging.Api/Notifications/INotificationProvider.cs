using ReliableMessaging.Api.Contracts;

namespace ReliableMessaging.Api.Notifications;

public interface INotificationProvider
{
    Task SendAsync(NotificationRequested notification, CancellationToken cancellationToken);
}
