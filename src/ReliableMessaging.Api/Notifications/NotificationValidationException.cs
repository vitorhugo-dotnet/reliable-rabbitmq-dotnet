namespace ReliableMessaging.Api.Notifications;

public sealed class NotificationValidationException(string message) : Exception(message);
