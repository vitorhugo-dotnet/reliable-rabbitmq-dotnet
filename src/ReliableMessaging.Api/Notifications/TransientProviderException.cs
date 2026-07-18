namespace ReliableMessaging.Api.Notifications;

public sealed class TransientProviderException(string message) : Exception(message);
