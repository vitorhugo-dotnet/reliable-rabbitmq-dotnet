using ReliableMessaging.Api.Notifications;

namespace ReliableMessaging.Tests.Notifications;

public sealed class CreateNotificationRequestTests
{
    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", "destination", "content", "correlationId")]
    [InlineData("11111111-1111-1111-1111-111111111111", "", "content", "destination")]
    [InlineData("11111111-1111-1111-1111-111111111111", "destination", "", "content")]
    public void Validate_rejects_missing_required_value(
        string correlationId,
        string destination,
        string content,
        string key)
    {
        var request = new CreateNotificationRequest(Guid.Parse(correlationId), destination, content);

        Assert.Contains(key, request.Validate());
    }
}
