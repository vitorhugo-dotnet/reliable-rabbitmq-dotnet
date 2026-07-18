# Reliable Messaging with MassTransit — Design

## Objective

Build a portfolio-ready .NET 10 service that publishes and processes notification events through MassTransit and RabbitMQ. The service distinguishes validation failures from transient provider failures, retries only the failures that may recover, moves exhausted messages to MassTransit's error queue, and supports auditable manual replay.

## Scope

The first phase includes an ASP.NET Core API with a hosted MassTransit consumer, RabbitMQ, PostgreSQL, Docker Compose, xUnit integration tests with Testcontainers, and k6 smoke/load tests. MassTransit's `notification-requested_error` queue is the operational dead-letter queue. Explicit RabbitMQ DLX configuration is outside this phase.

## Architecture

The API and consumer run in one deployable ASP.NET Core process while remaining separated by message contracts and interfaces. `POST /notifications` publishes `NotificationRequested` to RabbitMQ. `NotificationRequestedConsumer` invokes `FakeNotificationProvider`, which operates in `success`, `fail`, `flaky`, or `invalid` mode.

MassTransit applies three immediate retries and delayed redelivery after 10, 30, and 60 seconds for transient and unexpected exceptions. `NotificationValidationException` is excluded from both policies. A message that still fails is moved to `notification-requested_error`.

A MassTransit fault consumer records an administrative error entry in PostgreSQL from the emitted `Fault<NotificationRequested>`. The RabbitMQ error queue remains the broker-level source of failed envelopes, while PostgreSQL provides a durable, queryable catalog for the HTTP administration endpoints.

## Components and Boundaries

- `NotificationRequested` is the integration contract and carries `MessageId`, mandatory `CorrelationId`, destination, and content.
- The notifications endpoint validates the request, publishes the contract, and returns `202 Accepted` with its identifiers.
- `NotificationRequestedConsumer` coordinates processing and does not own provider simulation state.
- `FakeNotificationProvider` owns the selected mode and per-message flaky attempt counters. Flaky messages fail on their first attempts and later succeed without sharing counters with other messages.
- Provider failures use `TransientProviderException`; invalid content uses `NotificationValidationException`.
- `NotificationFaultConsumer` stores the failed payload, exception details, attempt information available from the fault, and identifiers in PostgreSQL.
- `ErrorCatalog` provides paginated reads and atomic, idempotent replay state transitions.
- Replay republishes the original logical notification with a new `MessageId` while preserving `CorrelationId`. It records the new identifier and never republishes the same catalog entry twice.

## HTTP API

- `POST /notifications` requires `correlationId`, destination, and content; returns `202 Accepted` with `messageId` and `correlationId`.
- `GET /notifications/errors?page=1&pageSize=20` returns paginated catalog entries.
- `POST /notifications/errors/{messageId}/replay` validates the stored payload, republishes once, and returns the existing replay result on repeated calls.
- `POST /provider/mode/success` selects successful processing.
- `POST /provider/mode/fail` selects persistent transient failure.
- `POST /provider/mode/flaky` selects recovery after initial transient failures.
- `POST /provider/mode/invalid` selects a non-retryable validation failure.

Provider mode is process-global for this demonstrator. Changing it affects messages processed after the change and is not intended as a multi-tenant production control plane.

## Error and Replay Semantics

Validation failures receive no immediate retry and no delayed redelivery. Transient failures receive three immediate retries, then redelivery at 10, 30, and 60 seconds. Unexpected failures follow the transient policy so a temporary infrastructure problem is not discarded prematurely.

After policy exhaustion, MassTransit moves the message to `notification-requested_error` and publishes a fault consumed by the catalog consumer. If PostgreSQL is unavailable, broker error handling remains intact and the catalog failure appears in structured logs. Repairing catalog gaps from broker data is an operational follow-up and is outside this phase.

Replay does not delete or acknowledge the original broker error message. This preserves the forensic envelope in the error queue. Because an invalid payload cannot be edited through this API, it must be corrected outside this MVP before a useful replay can occur.

## Persistence

The error catalog stores original `MessageId`, `CorrelationId`, serialized payload, exception type and message, recorded attempt count, failure timestamp, replay status, replay timestamp, and replay `MessageId`. Original `MessageId` is unique. Replay uses an atomic database update so concurrent requests cannot publish multiple replacements for the same entry.

## Observability

Structured logs include `MessageId`, `CorrelationId`, provider mode, retry/redelivery attempt when available, and final outcome. Health checks report API, RabbitMQ, and PostgreSQL readiness. The README explains how to inspect `notification-requested`, `notification-requested_error`, and fault-related queues in RabbitMQ Management.

## Deployment

Docker Compose runs the API, RabbitMQ with the Management UI, and PostgreSQL. Credentials are development-only defaults configurable through environment variables. RabbitMQ data and PostgreSQL data use named volumes. k6 is available under an optional `load-test` profile and is not part of normal service startup.

## Test Strategy

xUnit tests cover request validation, exception classification, provider modes, and replay idempotency. Focused Testcontainers integration tests use real RabbitMQ and PostgreSQL to verify valid consumption, flaky recovery, transient retry, validation without retry, movement to the error queue, catalog creation, replay, and `CorrelationId` preservation.

`tests/k6/smoke.js` verifies endpoint availability and a low-volume success flow. `tests/k6/load.js` publishes concurrent success-mode notifications with configurable stages. A separate controlled flaky scenario exercises retry without unintentionally filling the error queue. Smoke checks must all pass. Load thresholds are HTTP failure rate below 1% and `p95` latency for `POST /notifications` below 500 ms. These measurements cover API acceptance and broker publication, not completion of asynchronous processing.

## Acceptance Criteria

- A valid notification is published and consumed.
- A flaky notification is retried and eventually processed.
- A validation failure is not retried and reaches `notification-requested_error`.
- A persistently failing notification exhausts retry/redelivery and reaches the error queue.
- Failed messages appear in the PostgreSQL catalog and can be replayed idempotently.
- `CorrelationId` is mandatory and preserved through failure and replay.
- Logs expose correlation and retry/redelivery context.
- Docker Compose provides RabbitMQ Management and PostgreSQL.
- Focused xUnit/Testcontainers tests, k6 smoke, and k6 load scenarios are documented and executable.

## Deliberate Trade-offs

MassTransit error queues hide some RabbitMQ DLX mechanics but reduce custom broker plumbing and better represent common .NET enterprise practice. PostgreSQL duplicates selected failure data, but enables safe HTTP listing, replay idempotency, and history without destructively reading the error queue. Combining API and worker simplifies the portfolio deployment; contracts and interfaces preserve a later path to separate processes.
