using ReliableMessaging.Api.Errors;
using ReliableMessaging.Api.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace ReliableMessaging.Api.Endpoints;

public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/notifications", async (
            CreateNotificationRequest request,
            [FromServices] INotificationPublisher publisher,
            CancellationToken cancellationToken) =>
        {
            var errors = request.Validate();
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var response = await publisher.PublishAsync(request, cancellationToken);
            return Results.Accepted($"/notifications/{response.MessageId}", response);
        });

        endpoints.MapGet("/notifications/errors", async (
            int? page,
            int? pageSize,
            [FromServices] IErrorCatalog catalog,
            CancellationToken cancellationToken) =>
        {
            var selectedPage = page ?? 1;
            var selectedPageSize = pageSize ?? 20;
            if (selectedPage < 1 || selectedPageSize is < 1 or > 100)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["pagination"] = ["Page must be at least 1 and pageSize must be between 1 and 100."]
                });
            }

            return Results.Ok(await catalog.GetPageAsync(
                selectedPage,
                selectedPageSize,
                cancellationToken));
        });

        endpoints.MapPost("/notifications/errors/{messageId:guid}/replay", async (
            Guid messageId,
            [FromServices] ErrorReplayService replayService,
            CancellationToken cancellationToken) =>
        {
            var replay = await replayService.ReplayAsync(messageId, cancellationToken);
            return replay is null ? Results.NotFound() : Results.Ok(replay);
        });

        MapProviderMode(endpoints, "success", ProviderMode.Success);
        MapProviderMode(endpoints, "fail", ProviderMode.Fail);
        MapProviderMode(endpoints, "flaky", ProviderMode.Flaky);
        MapProviderMode(endpoints, "invalid", ProviderMode.Invalid);
        return endpoints;
    }

    private static void MapProviderMode(
        IEndpointRouteBuilder endpoints,
        string route,
        ProviderMode mode) =>
        endpoints.MapPost($"/provider/mode/{route}", ([FromServices] IProviderModeState state) =>
        {
            state.Set(mode);
            return Results.Ok(new { mode = mode.ToString().ToLowerInvariant() });
        });
}
