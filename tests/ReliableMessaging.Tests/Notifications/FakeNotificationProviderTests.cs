using Microsoft.Extensions.Logging.Abstractions;
using ReliableMessaging.Api.Contracts;
using ReliableMessaging.Api.Notifications;

namespace ReliableMessaging.Tests.Notifications;

public sealed class FakeNotificationProviderTests
{
    [Fact]
    public async Task Flaky_fails_twice_per_message_then_succeeds()
    {
        var state = new ProviderModeState();
        state.Set(ProviderMode.Flaky);
        var provider = new FakeNotificationProvider(
            state,
            NullLogger<FakeNotificationProvider>.Instance);
        var message = NewMessage();

        await Assert.ThrowsAsync<TransientProviderException>(
            () => provider.SendAsync(message, default));
        await Assert.ThrowsAsync<TransientProviderException>(
            () => provider.SendAsync(message, default));
        await provider.SendAsync(message, default);
    }

    [Fact]
    public async Task Flaky_tracks_attempts_independently_per_message()
    {
        var state = new ProviderModeState();
        state.Set(ProviderMode.Flaky);
        var provider = new FakeNotificationProvider(
            state,
            NullLogger<FakeNotificationProvider>.Instance);

        await Assert.ThrowsAsync<TransientProviderException>(
            () => provider.SendAsync(NewMessage(), default));
        await Assert.ThrowsAsync<TransientProviderException>(
            () => provider.SendAsync(NewMessage(), default));
    }

    [Fact]
    public async Task Invalid_throws_non_transient_validation_exception()
    {
        var state = new ProviderModeState();
        state.Set(ProviderMode.Invalid);
        var provider = new FakeNotificationProvider(
            state,
            NullLogger<FakeNotificationProvider>.Instance);

        await Assert.ThrowsAsync<NotificationValidationException>(
            () => provider.SendAsync(NewMessage(), default));
    }

    private static NotificationRequested NewMessage() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "user@example.com", "hello");
}
