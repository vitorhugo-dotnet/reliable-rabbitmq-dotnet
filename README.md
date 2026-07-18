# reliable-messaging-masstransit

Exemplo de mensageria confiável com .NET 10, MassTransit, RabbitMQ e PostgreSQL. O projeto demonstra retry imediato, delayed redelivery, fila operacional de erro, catálogo pesquisável de falhas e replay manual idempotente.

```mermaid
flowchart LR
    API["Notification API"] --> Bus["MassTransit Bus"]
    Bus --> Q["notification-requested"]
    Q --> Consumer["Notification Consumer"]
    Consumer --> Provider["Fake Provider"]
    Consumer -->|"retry / redelivery"| Q
    Consumer -->|"falha final"| ErrorQ["notification-requested_error"]
    ErrorQ --> Catalog["PostgreSQL error catalog"]
    Catalog --> Admin["Replay endpoint"]
    Admin --> Bus
```

## Executar

Pré-requisitos: Docker Desktop com Compose. Para executar testes .NET localmente, instale o SDK .NET 10.

```powershell
docker compose up -d --build --wait
```

- API: `http://localhost:8080`
- Health: `http://localhost:8080/health`
- RabbitMQ Management: `http://localhost:15672` (`guest` / `guest`)
- PostgreSQL: `localhost:5432` (`postgres` / `postgres`)

Pare os containers com `docker compose down`. Os dados ficam nos volumes nomeados `rabbitmq-data` e `postgres-data`. Use `docker compose down -v` somente quando quiser apagar deliberadamente filas e banco locais.

## Fluxos HTTP

Publicar uma notificação:

```powershell
$correlationId = [guid]::NewGuid()
Invoke-RestMethod -Method Post -Uri http://localhost:8080/notifications -ContentType application/json -Body (@{
  correlationId = $correlationId
  destination = 'user@example.com'
  content = 'Olá'
} | ConvertTo-Json)
```

O endpoint exige `correlationId`, `destination` e `content` e retorna `202 Accepted` com `messageId` e `correlationId`.

Modos do provider:

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:8080/provider/mode/success
Invoke-RestMethod -Method Post -Uri http://localhost:8080/provider/mode/flaky
Invoke-RestMethod -Method Post -Uri http://localhost:8080/provider/mode/fail
Invoke-RestMethod -Method Post -Uri http://localhost:8080/provider/mode/invalid
```

- `success`: conclui na primeira tentativa.
- `flaky`: falha duas vezes por `messageId` e conclui na terceira chamada.
- `fail`: sempre lança `TransientProviderException`.
- `invalid`: lança `NotificationValidationException`, sem retry ou redelivery.

Consultar o catálogo e repetir uma mensagem:

```powershell
Invoke-RestMethod http://localhost:8080/notifications/errors?page=1`&pageSize=20
Invoke-RestMethod -Method Post http://localhost:8080/notifications/errors/{messageId}/replay
```

O replay cria um novo `messageId`, preserva o `correlationId` e é idempotente por mensagem original. Repetir a mesma chamada devolve o identificador já reservado sem publicar novamente. A mensagem forense original continua na fila de erro. O MVP não oferece edição do payload inválido.

## Política de falhas

Falhas transitórias recebem 3 retries imediatos. Se continuarem falhando, a entrega original e cada uma das 3 redeliveries (10s, 30s e 60s) executam até quatro chamadas, totalizando no máximo 16 tentativas. Erros inesperados seguem a mesma política.

`NotificationValidationException` é ignorada por ambas as políticas, portanto executa uma única vez. Quando o processamento termina em erro, o MassTransit move o envelope para `notification-requested_error` e publica `Fault<NotificationRequested>` para `notification-faults`, que registra o catálogo no PostgreSQL.

No RabbitMQ puro, uma DLQ costuma ser configurada com Dead Letter Exchange (DLX). Nesta fase, `notification-requested_error` é a DLQ operacional gerenciada pelo MassTransit. Um DLX explícito ficou deliberadamente fora do escopo.

## RabbitMQ Management

Abra `http://localhost:15672`, entre com `guest` / `guest` e acesse **Queues and Streams**. As filas principais são:

- `notification-requested`: consumo normal.
- `notification-requested_error`: mensagens que terminaram em erro.
- `notification-faults`: consumer do fault usado para alimentar o catálogo.

Para demonstrar a fila de erro rapidamente, selecione `invalid`, publique uma mensagem e atualize a tela. Para demonstrar o ciclo longo, selecione `fail`; o envio somente chegará à fila de erro após os retries e as redeliveries de 10s, 30s e 60s.

## Logs

Os logs estruturados carregam `MessageId`, `CorrelationId`, `RetryAttempt`, `ProviderAttempt`, `ProviderMode` e resultado. Veja-os com:

```powershell
docker compose logs -f api
```

## Testes

Teste unitário e de integração focado:

```powershell
dotnet test tests/ReliableMessaging.Tests/ReliableMessaging.Tests.csproj --logger "console;verbosity=minimal"
```

O teste `ContainerInfrastructureTests` usa Testcontainers com RabbitMQ e PostgreSQL reais. Docker precisa estar disponível.

Smoke test k6:

```powershell
docker compose --profile load-test run --rm k6 run /scripts/smoke.js
```

Load test k6 com configuração curta:

```powershell
docker compose --profile load-test run --rm -e TARGET_VUS=10 -e RAMP_UP=5s -e STEADY=10s -e RAMP_DOWN=5s k6 run /scripts/load.js
```

Cenário flaky controlado:

```powershell
docker compose --profile load-test run --rm k6 run /scripts/flaky.js
```

Os thresholds do load test exigem menos de 1% de falhas HTTP e p95 de `POST /notifications` abaixo de 500 ms. k6 mede aceitação HTTP e publicação no broker; `202 Accepted` não significa que o processamento assíncrono já terminou.

## Trade-offs

MassTransit reduz o código de infraestrutura e oferece uma história natural para aplicações .NET enterprise, mas abstrai detalhes de baixo nível do RabbitMQ. O catálogo PostgreSQL duplica parte dos dados da falha, porém torna listagem, histórico e replay idempotente seguros sem consumir destrutivamente a fila `_error`. API e worker compartilham um processo para simplificar o portfólio, enquanto contratos e interfaces permitem separá-los mais tarde.
