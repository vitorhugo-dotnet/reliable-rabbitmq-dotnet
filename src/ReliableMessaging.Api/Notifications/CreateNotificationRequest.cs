namespace ReliableMessaging.Api.Notifications;

public sealed record CreateNotificationRequest(Guid CorrelationId, string Destination, string Content)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();

        if (CorrelationId == Guid.Empty)
        {
            errors["correlationId"] = ["CorrelationId is required."];
        }

        if (string.IsNullOrWhiteSpace(Destination))
        {
            errors["destination"] = ["Destination is required."];
        }

        if (string.IsNullOrWhiteSpace(Content))
        {
            errors["content"] = ["Content is required."];
        }

        return errors;
    }
}
