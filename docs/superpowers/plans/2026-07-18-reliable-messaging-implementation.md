# Reliable Messaging with MassTransit Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a .NET 10 API/worker that demonstrates MassTransit retry, delayed redelivery, an operational error queue, a durable PostgreSQL error catalog, idempotent replay, and xUnit/Testcontainers plus k6 verification.

**Architecture:** One ASP.NET Core process hosts HTTP endpoints and two MassTransit consumers. RabbitMQ carries notifications and faults; PostgreSQL stores a queryable failure catalog and replay state. Provider behavior, persistence, messaging configuration, and endpoints remain separate, focused units.

**Tech Stack:** .NET 10, ASP.NET Core Minimal APIs, MassTransit RabbitMQ 8.5.9, EF Core/Npgsql 10.0.3, RabbitMQ 4 Management, PostgreSQL 18, xUnit, Testcontainers 4.13.0, k6.

## Global Constraints

- Target `net10.0` and keep the API and hosted consumer in one deployable process.
- Use MassTransit with RabbitMQ; `notification-requested_error` is the operational DLQ.
- Apply 3 immediate retries and delayed redelivery at 10, 30, and 60 seconds.
- Do not retry or redeliver `NotificationValidationException`.
- Require and preserve `CorrelationId` through publish, failure, and replay.
- Store failure metadata and idempotent replay state in PostgreSQL.
- Do not add explicit RabbitMQ DLX configuration in this phase.
- Do not delete the original error-queue envelope during replay.
- Run only the smallest test command relevant to each task.

---

## File Map

- `reliable-messaging-masstransit.slnx`: solution membership.
- `src/ReliableMessaging.Api/ReliableMessaging.Api.csproj`: runtime dependencies and .NET target.
- `src/ReliableMessaging.Api/Contracts/NotificationRequested.cs`: integration contract.
- `src/ReliableMessaging.Api/Notifications/*`: request validation, provider modes, provider interface/implementation, exceptions, and notification consumer.
- `src/ReliableMessaging.Api/Errors/*`: error entity, EF context, fault consumer, catalog, DTOs, and replay service.
- `src/ReliableMessaging.Api/Messaging/MessagingRegistration.cs`: MassTransit topology and policies.
- `src/ReliableMessaging.Api/Program.cs`: composition root and HTTP routes only.
- `tests/ReliableMessaging.Tests/*`: focused unit and container-backed integration tests.
- `tests/k6/smoke.js`, `tests/k6/load.js`, `tests/k6/flaky.js`: external smoke and load scenarios.
- `Dockerfile`, `compose.yml`, `.dockerignore`: runnable local stack.
- `README.md`: architecture, operations, commands, and queue inspection.

### Task 1: Solution skeleton and notification contract

**Files:**
- Create: `reliable-messaging-masstransit.slnx`
- Create: `src/ReliableMessaging.Api/ReliableMessaging.Api.csproj`
- Create: `src/ReliableMessaging.Api/Contracts/NotificationRequested.cs`
- Create: `src/ReliableMessaging.Api/Notifications/CreateNotificationRequest.cs`
- Create: `tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj`
- Create: `tests/ReliableMessaging.Tests/Notifications/CreateNotificationRequestTests.cs`

**Interfaces:**
- Produces: `NotificationRequested(Guid MessageId, Guid CorrelationId, string Destination, string Content)`.
- Produces: `CreateNotificationRequest.Validate()` returning `Dictionary<string,string[]>`.

- [ ] **Step 1: Scaffold the solution and projects**

```powershell
dotnet new sln --name reliable-messaging-masstransit --format slnx
dotnet new webapi -n ReliableMessaging.Api -o src/ReliableMessaging.Api --framework net10.0 --no-openapi
dotnet new xunit -n ReliableMessaging.Tests -o tests/ReliableMessaging.Tests --framework net10.0
dotnet sln reliable-messaging-masstransit.slnx add src/ReliableMessaging.Api/ReliableMessaging.Api.csproj tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj
dotnet add tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj reference src/ReliableMessaging.Api/ReliableMessaging.Api.csproj
```

- [ ] **Step 2: Write the failing request-validation tests**

```csharp
[Theory]
[InlineData("00000000-0000-0000-0000-000000000000", "destination", "content", "correlationId")]
[InlineData("11111111-1111-1111-1111-111111111111", "", "content", "destination")]
[InlineData("11111111-1111-1111-1111-111111111111", "destination", "", "content")]
public void Validate_rejects_missing_required_value(string correlationId, string destination, string content, string key)
{
    var request = new CreateNotificationRequest(Guid.Parse(correlationId), destination, content);
    Assert.Contains(key, request.Validate());
}
```

- [ ] **Step 3: Run the test and confirm RED**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~CreateNotificationRequestTests`

Expected: compilation fails because `CreateNotificationRequest` does not exist.

- [ ] **Step 4: Add the minimal contract and validation implementation**

```csharp
public sealed record NotificationRequested(Guid MessageId, Guid CorrelationId, string Destination, string Content);

public sealed record CreateNotificationRequest(Guid CorrelationId, string Destination, string Content)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (CorrelationId == Guid.Empty) errors["correlationId"] = ["CorrelationId is required."];
        if (string.IsNullOrWhiteSpace(Destination)) errors["destination"] = ["Destination is required."];
        if (string.IsNullOrWhiteSpace(Content)) errors["content"] = ["Content is required."];
        return errors;
    }
}
```

- [ ] **Step 5: Run the focused test and build**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~CreateNotificationRequestTests`

Expected: all selected tests pass.

Run: `dotnet build reliable-messaging-masstransit.slnx --no-restore`

Expected: build succeeds with zero errors.

- [ ] **Step 6: Commit**

```powershell
git add reliable-messaging-masstransit.slnx src tests
git commit -m "feat: add notification contract and validation"
```

### Task 2: Fake provider and consumer behavior

**Files:**
- Create: `src/ReliableMessaging.Api/Notifications/ProviderMode.cs`
- Create: `src/ReliableMessaging.Api/Notifications/IProviderModeState.cs`
- Create: `src/ReliableMessaging.Api/Notifications/ProviderModeState.cs`
- Create: `src/ReliableMessaging.Api/Notifications/INotificationProvider.cs`
- Create: `src/ReliableMessaging.Api/Notifications/FakeNotificationProvider.cs`
- Create: `src/ReliableMessaging.Api/Notifications/TransientProviderException.cs`
- Create: `src/ReliableMessaging.Api/Notifications/NotificationValidationException.cs`
- Create: `src/ReliableMessaging.Api/Notifications/NotificationRequestedConsumer.cs`
- Test: `tests/ReliableMessaging.Tests/Notifications/FakeNotificationProviderTests.cs`

**Interfaces:**
- Consumes: `NotificationRequested` from Task 1.
- Produces: `IProviderModeState.Mode`, `IProviderModeState.Set(ProviderMode)`.
- Produces: `INotificationProvider.SendAsync(NotificationRequested,CancellationToken)`.
- Produces: MassTransit `IConsumer<NotificationRequested>`.

- [ ] **Step 1: Add MassTransit test/runtime packages**

```powershell
dotnet add src/ReliableMessaging.Api/ReliableMessaging.Api.csproj package MassTransit.RabbitMQ --version 8.5.9
dotnet add tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj package MassTransit.TestFramework --version 8.5.9
```

- [ ] **Step 2: Write failing provider-mode tests**

```csharp
[Fact]
public async Task Flaky_fails_twice_per_message_then_succeeds()
{
    var state = new ProviderModeState();
    state.Set(ProviderMode.Flaky);
    var provider = new FakeNotificationProvider(state, NullLogger<FakeNotificationProvider>.Instance);
    var message = new NotificationRequested(Guid.NewGuid(), Guid.NewGuid(), "user@example.com", "hello");
    await Assert.ThrowsAsync<TransientProviderException>(() => provider.SendAsync(message, default));
    await Assert.ThrowsAsync<TransientProviderException>(() => provider.SendAsync(message, default));
    await provider.SendAsync(message, default);
}

[Fact]
public async Task Invalid_throws_non_transient_validation_exception()
{
    var state = new ProviderModeState();
    state.Set(ProviderMode.Invalid);
    var provider = new FakeNotificationProvider(state, NullLogger<FakeNotificationProvider>.Instance);
    await Assert.ThrowsAsync<NotificationValidationException>(() =>
        provider.SendAsync(new(Guid.NewGuid(), Guid.NewGuid(), "destination", "content"), default));
}
```

- [ ] **Step 3: Run tests and confirm RED**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~FakeNotificationProviderTests`

Expected: compilation fails because provider types do not exist.

- [ ] **Step 4: Implement minimal provider and consumer**

Use a thread-safe `ConcurrentDictionary<Guid,int>` for flaky attempts. `Success` returns, `Fail` always throws `TransientProviderException`, `Flaky` throws while the per-message count is at most two, and `Invalid` always throws `NotificationValidationException`. The consumer calls `SendAsync` and logs a scope containing `MessageId`, `CorrelationId`, and `GetRetryAttempt()`.

```csharp
public sealed class NotificationRequestedConsumer(INotificationProvider provider, ILogger<NotificationRequestedConsumer> logger)
    : IConsumer<NotificationRequested>
{
    public async Task Consume(ConsumeContext<NotificationRequested> context)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["MessageId"] = context.Message.MessageId,
            ["CorrelationId"] = context.Message.CorrelationId,
            ["RetryAttempt"] = context.GetRetryAttempt()
        });
        await provider.SendAsync(context.Message, context.CancellationToken);
        logger.LogInformation("Notification processed");
    }
}
```

- [ ] **Step 5: Run focused provider tests**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~FakeNotificationProviderTests`

Expected: both tests pass.

- [ ] **Step 6: Commit**

```powershell
git add src/ReliableMessaging.Api/Notifications tests/ReliableMessaging.Tests/Notifications
git commit -m "feat: simulate notification provider failures"
```

### Task 3: PostgreSQL error catalog and idempotent replay state

**Files:**
- Modify: `src/ReliableMessaging.Api/ReliableMessaging.Api.csproj`
- Create: `src/ReliableMessaging.Api/Errors/ErrorRecord.cs`
- Create: `src/ReliableMessaging.Api/Errors/ErrorCatalogDbContext.cs`
- Create: `src/ReliableMessaging.Api/Errors/IErrorCatalog.cs`
- Create: `src/ReliableMessaging.Api/Errors/ErrorCatalog.cs`
- Create: `src/ReliableMessaging.Api/Errors/PagedResult.cs`
- Create: `src/ReliableMessaging.Api/Errors/ReplayReservation.cs`
- Create: `tests/ReliableMessaging.Tests/Errors/ErrorCatalogTests.cs`

**Interfaces:**
- Produces: `IErrorCatalog.AddAsync(ErrorRecord,CancellationToken)`.
- Produces: `IErrorCatalog.GetPageAsync(int,int,CancellationToken)`.
- Produces: `IErrorCatalog.ReserveReplayAsync(Guid originalMessageId,Guid replayMessageId,CancellationToken)` returning an existing or newly reserved replay identifier.

- [ ] **Step 1: Add EF Core packages**

```powershell
dotnet add src/ReliableMessaging.Api/ReliableMessaging.Api.csproj package Npgsql.EntityFrameworkCore.PostgreSQL --version 10.0.3
dotnet add src/ReliableMessaging.Api/ReliableMessaging.Api.csproj package Microsoft.EntityFrameworkCore.Design --version 10.0.3
dotnet add tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj package Microsoft.EntityFrameworkCore.Sqlite --version 10.0.3
```

- [ ] **Step 2: Write a failing concurrent replay reservation test**

```csharp
[Fact]
public async Task ReserveReplay_returns_same_identifier_after_first_reservation()
{
    await using var db = CreateSqliteContext();
    var original = ErrorRecord.Create(messageId, correlationId, payload, "TransientProviderException", "failed", 7, now);
    db.ErrorRecords.Add(original);
    await db.SaveChangesAsync();
    var catalog = new ErrorCatalog(db);
    var first = await catalog.ReserveReplayAsync(messageId, firstReplayId, default);
    var second = await catalog.ReserveReplayAsync(messageId, secondReplayId, default);
    Assert.Equal(first.ReplayMessageId, second.ReplayMessageId);
    Assert.Equal(firstReplayId, second.ReplayMessageId);
}
```

- [ ] **Step 3: Run and confirm RED**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~ErrorCatalogTests`

Expected: compilation fails because catalog types do not exist.

- [ ] **Step 4: Implement the entity, EF mapping, paging, and replay reservation**

Map `OriginalMessageId` as primary key, `Payload` as `jsonb`, and add indexes on `FailedAtUtc` and `CorrelationId`. `ReserveReplayAsync` must load the row, return its existing replay ID if present, otherwise set `ReplayMessageId`, `ReplayReservedAtUtc`, save, and translate `DbUpdateConcurrencyException` by reloading the stored replay ID. Add a concurrency token to prevent duplicate reservation.

- [ ] **Step 5: Run catalog tests**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~ErrorCatalogTests`

Expected: catalog paging and replay reservation tests pass.

- [ ] **Step 6: Commit**

```powershell
git add src/ReliableMessaging.Api/Errors src/ReliableMessaging.Api/ReliableMessaging.Api.csproj tests/ReliableMessaging.Tests/Errors
git commit -m "feat: add durable error catalog"
```

### Task 4: MassTransit topology, retry/redelivery, and fault capture

**Files:**
- Create: `src/ReliableMessaging.Api/Messaging/MessagingRegistration.cs`
- Create: `src/ReliableMessaging.Api/Errors/NotificationFaultConsumer.cs`
- Create: `tests/ReliableMessaging.Tests/Integration/MessagingPolicyTests.cs`
- Create: `tests/ReliableMessaging.Tests/Integration/MessagingContainersFixture.cs`

**Interfaces:**
- Consumes: `NotificationRequestedConsumer`, `NotificationFaultConsumer`, `IErrorCatalog`.
- Produces: `AddReliableMessaging(IServiceCollection,IConfiguration)`.

- [ ] **Step 1: Add Testcontainers dependencies**

```powershell
dotnet add tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj package Testcontainers.RabbitMq --version 4.13.0
dotnet add tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj package Testcontainers.PostgreSql --version 4.13.0
dotnet add tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj package RabbitMQ.Client
```

- [ ] **Step 2: Write failing container integration tests**

Implement one shared `IAsyncLifetime` fixture that starts only RabbitMQ and PostgreSQL containers. Write focused facts that publish uniquely identified messages and poll with bounded timeouts:

```csharp
[Fact]
public async Task Invalid_message_has_one_provider_attempt_and_reaches_error_queue()
{
    var message = fixture.NewMessage();
    fixture.ProviderMode.Set(ProviderMode.Invalid);
    await fixture.PublishAsync(message);
    var error = await fixture.WaitForErrorAsync(message.MessageId, TimeSpan.FromSeconds(15));
    Assert.Equal(1, fixture.Attempts.For(message.MessageId));
    Assert.Equal(message.CorrelationId, error.CorrelationId);
    Assert.Equal(1u, await fixture.GetQueueMessageCountAsync("notification-requested_error"));
}

[Fact]
public async Task Flaky_message_retries_and_is_consumed_without_error_record()
{
    var message = fixture.NewMessage();
    fixture.ProviderMode.Set(ProviderMode.Flaky);
    await fixture.PublishAsync(message);
    await fixture.WaitForProcessedAsync(message.MessageId, TimeSpan.FromSeconds(15));
    Assert.Equal(3, fixture.Attempts.For(message.MessageId));
    Assert.Null(await fixture.FindErrorAsync(message.MessageId));
}

[Fact]
public async Task Persistent_failure_exhausts_policy_and_is_cataloged()
{
    var message = fixture.NewMessage();
    fixture.ProviderMode.Set(ProviderMode.Fail);
    await fixture.PublishAsync(message);
    var error = await fixture.WaitForErrorAsync(message.MessageId, TimeSpan.FromSeconds(20));
    Assert.Equal(16, fixture.Attempts.For(message.MessageId));
    Assert.Equal(nameof(TransientProviderException), error.ExceptionType);
}
```

The fixture exposes the exact helpers used above: `NewMessage`, `PublishAsync`, `WaitForProcessedAsync`, `WaitForErrorAsync`, `FindErrorAsync`, `GetQueueMessageCountAsync`, `ProviderMode`, and `Attempts.For`. The test host overrides production redelivery delays to 50, 100, and 150 ms while preserving the same policy shape.

- [ ] **Step 3: Run and confirm RED**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~MessagingPolicyTests`

Expected: compilation fails because messaging registration and fault consumer are missing.

- [ ] **Step 4: Implement retry/redelivery and fault capture**

```csharp
e.UseDelayedRedelivery(r =>
{
    r.Ignore<NotificationValidationException>();
    r.Intervals(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(60));
});
e.UseMessageRetry(r =>
{
    r.Ignore<NotificationValidationException>();
    r.Immediate(3);
});
e.ConfigureConsumer<NotificationRequestedConsumer>(context);
```

Configure the endpoint name explicitly as `notification-requested`. Configure RabbitMQ delayed exchange scheduling. `NotificationFaultConsumer : IConsumer<Fault<NotificationRequested>>` extracts the original payload, exception info, correlation, timestamps, and attempt metadata, then performs an idempotent catalog insert.

- [ ] **Step 5: Run only policy integration tests**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~MessagingPolicyTests --logger "console;verbosity=minimal"`

Expected: valid/flaky/invalid/persistent policy tests pass with zero failures.

- [ ] **Step 6: Commit**

```powershell
git add src/ReliableMessaging.Api/Messaging src/ReliableMessaging.Api/Errors/NotificationFaultConsumer.cs tests/ReliableMessaging.Tests/Integration
git commit -m "feat: configure retry redelivery and error capture"
```

### Task 5: HTTP endpoints, replay service, and health checks

**Files:**
- Modify: `src/ReliableMessaging.Api/Program.cs`
- Modify: `src/ReliableMessaging.Api/appsettings.json`
- Create: `src/ReliableMessaging.Api/Errors/ErrorReplayService.cs`
- Create: `src/ReliableMessaging.Api/Errors/ErrorResponse.cs`
- Create: `tests/ReliableMessaging.Tests/Api/NotificationEndpointsTests.cs`

**Interfaces:**
- Produces the eight specified HTTP endpoints plus `GET /health`.
- Produces: `ErrorReplayService.ReplayAsync(Guid,CancellationToken)`.

- [ ] **Step 1: Add test host and health packages**

```powershell
dotnet add tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj package Microsoft.AspNetCore.Mvc.Testing --version 10.0.9
dotnet add src/ReliableMessaging.Api/ReliableMessaging.Api.csproj package AspNetCore.HealthChecks.NpgSql
dotnet add src/ReliableMessaging.Api/ReliableMessaging.Api.csproj package AspNetCore.HealthChecks.Rabbitmq
```

- [ ] **Step 2: Write failing API tests**

```csharp
[Fact]
public async Task Post_notifications_requires_correlation_id()
{
    var response = await client.PostAsJsonAsync("/notifications", new CreateNotificationRequest(Guid.Empty, "to", "body"));
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
    Assert.Contains("correlationId", problem!.Errors);
}

[Fact]
public async Task Post_notifications_returns_accepted_identifiers()
{
    var correlationId = Guid.NewGuid();
    var response = await client.PostAsJsonAsync("/notifications", new CreateNotificationRequest(correlationId, "to", "body"));
    Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    var result = await response.Content.ReadFromJsonAsync<NotificationAcceptedResponse>();
    Assert.NotEqual(Guid.Empty, result!.MessageId);
    Assert.Equal(correlationId, result.CorrelationId);
}

[Fact]
public async Task Replay_twice_returns_same_replay_message_id()
{
    var originalId = await factory.SeedErrorAsync();
    var first = await client.PostAsync($"/notifications/errors/{originalId}/replay", null);
    var second = await client.PostAsync($"/notifications/errors/{originalId}/replay", null);
    var firstBody = await first.Content.ReadFromJsonAsync<ReplayResponse>();
    var secondBody = await second.Content.ReadFromJsonAsync<ReplayResponse>();
    Assert.Equal(firstBody!.ReplayMessageId, secondBody!.ReplayMessageId);
    Assert.Equal(1, factory.Published.Count(x => x.MessageId == firstBody.ReplayMessageId));
}

[Theory]
[InlineData("success", ProviderMode.Success)]
[InlineData("fail", ProviderMode.Fail)]
[InlineData("flaky", ProviderMode.Flaky)]
[InlineData("invalid", ProviderMode.Invalid)]
public async Task Provider_mode_endpoint_changes_mode(string route, ProviderMode expected)
{
    var response = await client.PostAsync($"/provider/mode/{route}", null);
    response.EnsureSuccessStatusCode();
    Assert.Equal(expected, factory.ProviderMode.Mode);
}
```

Create `ReliableMessagingApiFactory` in the same test file. It replaces RabbitMQ with MassTransit's in-memory test harness, PostgreSQL with a unique in-memory SQLite connection, and exposes `ProviderMode`, captured `Published` messages, and `SeedErrorAsync`. Add `NotificationAcceptedResponse(Guid MessageId, Guid CorrelationId)` and `ReplayResponse(Guid OriginalMessageId, Guid ReplayMessageId, bool AlreadyReplayed)` to the runtime error/notification response files so the tests and endpoints share exact response shapes.

- [ ] **Step 3: Run and confirm RED**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~NotificationEndpointsTests`

Expected: requests return 404 because endpoints do not exist.

- [ ] **Step 4: Implement replay and map endpoints**

Keep `Program.cs` as composition only. For notification publish, create a new `MessageId`, set MassTransit `CorrelationId`, publish, and return `Results.Accepted`. For replay, reserve the new ID atomically before publish; repeated calls return the reserved ID without publishing again. Validate paging to `page >= 1` and `1 <= pageSize <= 100`. Map all four provider mode POST routes and `MapHealthChecks("/health")`.

- [ ] **Step 5: Run focused endpoint tests**

Run: `dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --filter FullyQualifiedName~NotificationEndpointsTests`

Expected: all selected endpoint tests pass.

- [ ] **Step 6: Commit**

```powershell
git add src/ReliableMessaging.Api/Program.cs src/ReliableMessaging.Api/appsettings.json src/ReliableMessaging.Api/Errors tests/ReliableMessaging.Tests/Api
git commit -m "feat: expose notification and replay endpoints"
```

### Task 6: Docker Compose and k6 smoke/load scenarios

**Files:**
- Create: `Dockerfile`
- Create: `.dockerignore`
- Create: `compose.yml`
- Create: `tests/k6/smoke.js`
- Create: `tests/k6/load.js`
- Create: `tests/k6/flaky.js`

**Interfaces:**
- Consumes: HTTP endpoints from Task 5.
- Produces: default Compose stack and optional `load-test` profile.

- [ ] **Step 1: Write smoke and load scripts before container configuration**

```javascript
import http from 'k6/http';
import { check } from 'k6';
import { randomUUID } from 'https://jslib.k6.io/k6-utils/1.4.0/index.js';

export const options = { vus: 1, iterations: 1, thresholds: { checks: ['rate==1'] } };
export default function () {
  http.post(`${__ENV.BASE_URL}/provider/mode/success`);
  const response = http.post(`${__ENV.BASE_URL}/notifications`, JSON.stringify({
    correlationId: randomUUID(), destination: 'smoke@example.com', content: 'smoke'
  }), { headers: { 'Content-Type': 'application/json' } });
  check(response, { 'notification accepted': r => r.status === 202 });
}
```

`load.js` must use configurable `RAMP_UP`, `STEADY`, `RAMP_DOWN`, and `TARGET_VUS`, with thresholds `http_req_failed: rate<0.01` and `http_req_duration{endpoint:notifications}: p(95)<500`. Add the tag explicitly to notification requests. `flaky.js` uses one VU and a small fixed iteration count.

- [ ] **Step 2: Run script syntax checks and confirm the expected environment failure**

Run: `docker run --rm -i grafana/k6:latest inspect - < tests/k6/smoke.js`

Expected: script parses; execution is not attempted because the stack does not exist yet.

- [ ] **Step 3: Add multi-stage Dockerfile and Compose services**

Use `mcr.microsoft.com/dotnet/sdk:10.0` for build and `mcr.microsoft.com/dotnet/aspnet:10.0` for runtime. Compose services: `api`, `rabbitmq:4-management`, `postgres:18-alpine`, and profile-gated `grafana/k6:latest`. Add health checks and named volumes; expose API 8080, RabbitMQ 5672/15672, and PostgreSQL 5432. Configure API connection settings with environment variables and service hostnames.

- [ ] **Step 4: Verify Compose rendering and smoke flow**

Run: `docker compose config --quiet`

Expected: exit code 0.

Run: `docker compose up -d --build --wait`

Expected: API, RabbitMQ, and PostgreSQL become healthy.

Run: `docker compose --profile load-test run --rm k6 run /scripts/smoke.js`

Expected: `checks` is 100% and threshold passes.

- [ ] **Step 5: Run the bounded load scenario**

Run: `docker compose --profile load-test run --rm -e TARGET_VUS=10 -e RAMP_UP=5s -e STEADY=10s -e RAMP_DOWN=5s k6 run /scripts/load.js`

Expected: HTTP failures stay below 1% and tagged notification `p95` stays below 500 ms on the local machine; if the environment cannot sustain the threshold, record actual measurements without weakening the committed threshold.

- [ ] **Step 6: Commit**

```powershell
git add Dockerfile .dockerignore compose.yml tests/k6
git commit -m "test: add container stack and k6 scenarios"
```

### Task 7: README and final focused verification

**Files:**
- Create: `README.md`
- Modify only if verification exposes a requirement defect: files from Tasks 1–6 and the matching focused test.

**Interfaces:**
- Documents all runtime and operational interfaces.

- [ ] **Step 1: Write the README**

Document prerequisites, `docker compose up -d --build --wait`, every endpoint with example requests, provider semantics, retry math, the distinction between MassTransit `_error` and RabbitMQ DLX, PostgreSQL catalog/replay behavior, RabbitMQ Management at `http://localhost:15672`, queue names, structured log fields, focused xUnit commands, and k6 smoke/load/flaky commands. Include the Mermaid architecture from the approved design and state that k6 measures acceptance/publication rather than asynchronous completion.

- [ ] **Step 2: Run the smallest complete automated verification**

Run: `dotnet test reliable-messaging-masstransit.slnx --logger "console;verbosity=minimal"`

Expected: all xUnit tests pass with zero failures.

Run: `dotnet build reliable-messaging-masstransit.slnx --no-restore`

Expected: build succeeds with zero errors and zero warnings introduced by project code.

Run: `docker compose config --quiet`

Expected: exit code 0.

Run: `docker compose --profile load-test run --rm k6 run /scripts/smoke.js`

Expected: all checks and thresholds pass.

- [ ] **Step 3: Verify acceptance criteria against evidence**

Confirm the test names/output demonstrate: valid consumption, flaky recovery, no validation retry, persistent-failure exhaustion, `_error` queue presence, PostgreSQL catalog creation, idempotent replay, and correlation preservation. Confirm README contains `notification-requested`, `notification-requested_error`, `correlationId`, `10s`, `30s`, `60s`, `k6`, and RabbitMQ Management instructions.

- [ ] **Step 4: Review the diff for scope**

Run: `git status --short` and `git diff --stat HEAD`.

Expected: only the files enumerated in this plan are changed; no generated `bin/`, `obj/`, Testcontainers data, secrets, or unrelated refactors appear.

- [ ] **Step 5: Commit documentation and any verified corrections**

```powershell
git add README.md
git commit -m "docs: explain reliable messaging operations"
```
