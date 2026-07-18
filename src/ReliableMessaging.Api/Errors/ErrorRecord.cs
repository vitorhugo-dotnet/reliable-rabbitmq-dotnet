namespace ReliableMessaging.Api.Errors;

public sealed class ErrorRecord
{
    private ErrorRecord()
    {
    }

    public Guid OriginalMessageId { get; private set; }
    public Guid CorrelationId { get; private set; }
    public string Payload { get; private set; } = string.Empty;
    public string ExceptionType { get; private set; } = string.Empty;
    public string ExceptionMessage { get; private set; } = string.Empty;
    public int Attempts { get; private set; }
    public DateTimeOffset FailedAtUtc { get; private set; }
    public Guid? ReplayMessageId { get; private set; }
    public DateTimeOffset? ReplayReservedAtUtc { get; private set; }
    public Guid Version { get; private set; }

    public static ErrorRecord Create(
        Guid originalMessageId,
        Guid correlationId,
        string payload,
        string exceptionType,
        string exceptionMessage,
        int attempts,
        DateTimeOffset failedAtUtc) => new()
        {
            OriginalMessageId = originalMessageId,
            CorrelationId = correlationId,
            Payload = payload,
            ExceptionType = exceptionType,
            ExceptionMessage = exceptionMessage,
            Attempts = attempts,
            FailedAtUtc = failedAtUtc,
            Version = Guid.NewGuid()
        };

    public bool TryReserveReplay(Guid replayMessageId, DateTimeOffset reservedAtUtc)
    {
        if (ReplayMessageId.HasValue)
        {
            return false;
        }

        ReplayMessageId = replayMessageId;
        ReplayReservedAtUtc = reservedAtUtc;
        Version = Guid.NewGuid();
        return true;
    }
}
