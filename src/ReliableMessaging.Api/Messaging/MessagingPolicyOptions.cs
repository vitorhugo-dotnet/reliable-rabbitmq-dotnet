namespace ReliableMessaging.Api.Messaging;

public sealed record MessagingPolicyOptions(
    int ImmediateRetryCount,
    TimeSpan[] RedeliveryIntervals)
{
    public static MessagingPolicyOptions Production { get; } = new(
        3,
        [TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(60)]);
}
