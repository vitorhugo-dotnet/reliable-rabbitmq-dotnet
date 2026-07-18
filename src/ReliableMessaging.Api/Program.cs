using Microsoft.EntityFrameworkCore;
using ReliableMessaging.Api.Endpoints;
using ReliableMessaging.Api.Errors;
using ReliableMessaging.Api.Messaging;
using ReliableMessaging.Api.Notifications;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ErrorCatalogDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("PostgreSql")));
builder.Services.AddScoped<IErrorCatalog, ErrorCatalog>();
builder.Services.AddScoped<ErrorReplayService>();
builder.Services.AddSingleton<IProviderModeState, ProviderModeState>();
builder.Services.AddSingleton<INotificationProvider, FakeNotificationProvider>();
builder.Services.AddScoped<INotificationPublisher, NotificationPublisher>();
builder.Services.AddReliableMessaging(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<ErrorCatalogDbContext>("postgresql");

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ErrorCatalogDbContext>();
    await dbContext.Database.EnsureCreatedAsync();
}

app.MapNotificationEndpoints();
app.MapHealthChecks("/health");
app.Run();

public partial class Program;
