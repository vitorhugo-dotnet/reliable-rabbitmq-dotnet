using MassTransit;
using ReliableMessaging.Api.Errors;
using ReliableMessaging.Api.Notifications;

namespace ReliableMessaging.Api.Messaging;

public static class MessagingRegistration
{
    public static IServiceCollection AddReliableMessaging(
        this IServiceCollection services,
        IConfiguration configuration,
        MessagingPolicyOptions? policy = null)
    {
        policy ??= MessagingPolicyOptions.Production;

        services.AddMassTransit(registration =>
        {
            registration.AddConsumer<NotificationRequestedConsumer>();
            registration.AddConsumer<NotificationFaultConsumer>();

            registration.UsingRabbitMq((context, bus) =>
            {
                var rabbit = configuration.GetSection("RabbitMq");
                bus.Host(
                    rabbit["Host"] ?? "localhost",
                    rabbit["VirtualHost"] ?? "/",
                    host =>
                    {
                        host.Username(rabbit["Username"] ?? "guest");
                        host.Password(rabbit["Password"] ?? "guest");
                    });
                bus.UseDelayedMessageScheduler();

                bus.ReceiveEndpoint("notification-requested", endpoint =>
                {
                    endpoint.UseDelayedRedelivery(redelivery =>
                    {
                        redelivery.Ignore<NotificationValidationException>();
                        redelivery.Intervals(policy.RedeliveryIntervals);
                    });
                    endpoint.UseMessageRetry(retry =>
                    {
                        retry.Ignore<NotificationValidationException>();
                        retry.Immediate(policy.ImmediateRetryCount);
                    });
                    endpoint.ConfigureConsumer<NotificationRequestedConsumer>(context);
                });

                bus.ReceiveEndpoint("notification-faults", endpoint =>
                    endpoint.ConfigureConsumer<NotificationFaultConsumer>(context));
            });
        });

        return services;
    }
}
