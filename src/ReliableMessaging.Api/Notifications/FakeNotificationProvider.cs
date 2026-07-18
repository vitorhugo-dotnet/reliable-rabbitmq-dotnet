using System.Collections.Concurrent;
using ReliableMessaging.Api.Contracts;

namespace ReliableMessaging.Api.Notifications;

public sealed class FakeNotificationProvider(
    IProviderModeState modeState,
    ILogger<FakeNotificationProvider> logger) : INotificationProvider
{
    private readonly ConcurrentDictionary<Guid, int> _attempts = new();

    public Task SendAsync(
        NotificationRequested notification,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var attempt = _attempts.AddOrUpdate(notification.MessageId, 1, (_, current) => current + 1);

        logger.LogInformation(
            "Provider attempt {ProviderAttempt} in mode {ProviderMode}",
            attempt,
            modeState.Mode);

        return modeState.Mode switch
        {
            ProviderMode.Success => Task.CompletedTask,
            ProviderMode.Fail => Task.FromException(
                new TransientProviderException("The notification provider is unavailable.")),
            ProviderMode.Flaky when attempt <= 2 => Task.FromException(
                new TransientProviderException("The notification provider failed temporarily.")),
            ProviderMode.Flaky => Task.CompletedTask,
            ProviderMode.Invalid => Task.FromException(
                new NotificationValidationException("The notification payload is invalid.")),
            _ => throw new InvalidOperationException($"Unsupported provider mode: {modeState.Mode}.")
        };
    }
}
