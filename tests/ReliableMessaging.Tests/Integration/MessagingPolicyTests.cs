using ReliableMessaging.Api.Messaging;

namespace ReliableMessaging.Tests.Integration;

public sealed class MessagingPolicyTests
{
    [Fact]
    public void Production_policy_has_three_immediate_retries_and_three_redeliveries()
    {
        var policy = MessagingPolicyOptions.Production;

        Assert.Equal(3, policy.ImmediateRetryCount);
        Assert.Equal(
            [TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(60)],
            policy.RedeliveryIntervals);
    }
}
