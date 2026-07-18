using MassTransit;
using ReliableMessaging.Api.Contracts;

namespace ReliableMessaging.Api.Notifications;

public sealed class NotificationRequestedConsumer(
    INotificationProvider provider,
    ILogger<NotificationRequestedConsumer> logger) : IConsumer<NotificationRequested>
{
    public async Task Consume(ConsumeContext<NotificationRequested> context)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["MessageId"] = context.Message.MessageId,
            ["CorrelationId"] = context.Message.CorrelationId,
            ["RetryAttempt"] = context.GetRetryAttempt()
        });

        await provider.SendAsync(context.Message, context.CancellationToken);
        logger.LogInformation("Notification processed");
    }
}
