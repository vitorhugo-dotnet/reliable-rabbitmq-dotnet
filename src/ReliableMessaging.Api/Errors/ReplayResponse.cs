namespace ReliableMessaging.Api.Errors;

public sealed record ReplayResponse(
    Guid OriginalMessageId,
    Guid ReplayMessageId,
    bool AlreadyReplayed);
