namespace ReliableMessaging.Api.Notifications;

public interface IProviderModeState
{
    ProviderMode Mode { get; }

    void Set(ProviderMode mode);
}
