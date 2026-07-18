using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ReliableMessaging.Api.Endpoints;
using ReliableMessaging.Api.Contracts;
using ReliableMessaging.Api.Notifications;

namespace ReliableMessaging.Tests.Api;

public sealed class NotificationEndpointsTests
{
    [Fact]
    public async Task Post_notifications_requires_correlation_id()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<INotificationPublisher, StubPublisher>();
        var app = builder.Build();
        app.MapNotificationEndpoints();
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await client.PostAsJsonAsync(
            "/notifications",
            new CreateNotificationRequest(Guid.Empty, "to", "body"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("correlationId", problem.Errors);
        await app.StopAsync();
    }

    private sealed class StubPublisher : INotificationPublisher
    {
        public Task<NotificationAcceptedResponse> PublishAsync(
            CreateNotificationRequest request,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task PublishAsync(
            NotificationRequested notification,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
