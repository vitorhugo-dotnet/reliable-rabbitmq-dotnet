using System.Text.Json;
using MassTransit;
using ReliableMessaging.Api.Contracts;
using ReliableMessaging.Api.Notifications;

namespace ReliableMessaging.Api.Errors;

public sealed class NotificationFaultConsumer(
    IErrorCatalog catalog,
    ILogger<NotificationFaultConsumer> logger) : IConsumer<Fault<NotificationRequested>>
{
    public async Task Consume(ConsumeContext<Fault<NotificationRequested>> context)
    {
        var fault = context.Message;
        var exception = fault.Exceptions.FirstOrDefault();
        var exceptionType = exception?.ExceptionType ?? "UnknownException";
        var attempts = exceptionType.EndsWith(
            nameof(NotificationValidationException),
            StringComparison.Ordinal)
            ? 1
            : 16;

        var error = ErrorRecord.Create(
            fault.Message.MessageId,
            fault.Message.CorrelationId,
            JsonSerializer.Serialize(fault.Message),
            exceptionType,
            exception?.Message ?? "Unknown failure",
            attempts,
            fault.Timestamp);

        await catalog.AddAsync(error, context.CancellationToken);
        logger.LogError(
            "Notification {MessageId} failed after {Attempts} attempts",
            error.OriginalMessageId,
            error.Attempts);
    }
}
