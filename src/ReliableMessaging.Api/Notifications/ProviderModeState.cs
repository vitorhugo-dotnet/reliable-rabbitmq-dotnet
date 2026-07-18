namespace ReliableMessaging.Api.Notifications;

public sealed class ProviderModeState : IProviderModeState
{
    private int _mode = (int)ProviderMode.Success;

    public ProviderMode Mode => (ProviderMode)Volatile.Read(ref _mode);

    public void Set(ProviderMode mode) => Interlocked.Exchange(ref _mode, (int)mode);
}
