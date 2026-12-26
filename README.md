# Payment Gateway Service

[![CI](https://github.com/mohamedibrahimeid1/payment-gateway-service/actions/workflows/ci.yml/badge.svg)](https://github.com/mohamedibrahimeid1/payment-gateway-service/actions/workflows/ci.yml)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-12-239120?logo=csharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)](https://www.postgresql.org/)
[![RabbitMQ](https://img.shields.io/badge/RabbitMQ-3.13-FF6600?logo=rabbitmq&logoColor=white)](https://www.rabbitmq.com/)
[![MassTransit](https://img.shields.io/badge/MassTransit-8.3-0B5FFF)](https://masstransit.io/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)](https://docs.docker.com/compose/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

A portfolio microservice that models how a merchant backend integrates with card and wallet processors. The API creates, captures, refunds, and queries payments; providers are simulated sandboxes; outbound processor calls go through typed `HttpClient`s with Polly; state changes are published through MassTransit using the EF Core transactional outbox and inbox.

This repository is original sample code written for demonstration. It does not contain employer systems, credentials, or proprietary processor integrations.

**Author:** Mohamed Ibrahim — Senior .NET backend developer, available for freelance work on Upwork.

## Architecture

Clean Architecture keeps payment rules independent of transport, persistence, and processor SDKs.

```mermaid
flowchart LR
    Client[Merchant / API client] --> Api[PaymentGateway.Api]
    Api --> App[PaymentGateway.Application]
    App --> Domain[PaymentGateway.Domain]
    App --> Ports[Application ports]
    Infra[PaymentGateway.Infrastructure] --> Ports
    Infra --> Pg[(PostgreSQL)]
    Infra --> CardHttp[Card sandbox HttpClient]
    Infra --> WalletHttp[Wallet sandbox HttpClient]
    CardHttp --> Sandbox[In-process sandbox endpoints]
    WalletHttp --> Sandbox
    Infra --> Outbox[EF Core outbox]
    Outbox --> Rmq[RabbitMQ]
    Rmq --> Inbox[EF Core inbox consumers]
    Inbox --> Pg
```

| Project | Responsibility |
| --- | --- |
| `PaymentGateway.Domain` | Payment aggregate, refund entity, status transitions, domain exceptions |
| `PaymentGateway.Application` | CQRS commands/queries, validators, provider and persistence ports |
| `PaymentGateway.Infrastructure` | EF Core, MassTransit outbox/inbox, HMAC verification, typed sandbox clients |
| `PaymentGateway.Api` | HTTP endpoints, ProblemDetails, Serilog, health checks, Swagger, sandbox host |
| `PaymentGateway.UnitTests` | Domain, handlers, validators, HMAC, provider strategy |
| `PaymentGateway.IntegrationTests` | End-to-end API tests with Testcontainers for PostgreSQL and RabbitMQ |

## Payment flow

```mermaid
sequenceDiagram
    participant M as Merchant
    participant API as Payments API
    participant P as IPaymentProvider
    participant S as Sandbox processor
    participant DB as PostgreSQL
    participant Bus as RabbitMQ

    M->>API: POST /api/payments + Idempotency-Key
    API->>DB: Insert Pending payment
    API->>P: Authorize
    P->>S: POST /sandbox/{card\|wallet}/authorize
    S-->>P: transaction id or decline
    alt declined
        API->>DB: Mark Failed + outbox PaymentFailed
        API-->>M: 201 Failed
    else authorized
        API->>DB: Mark Authorized
        opt captureImmediately
            API->>P: Capture
            P->>S: POST /sandbox/.../capture
            API->>DB: Mark Captured + outbox PaymentCompleted
        end
        API-->>M: 201 Authorized or Captured
    end
    Bus-->>API: Inbox consumer records PaymentCompleted
    M->>API: POST /api/webhooks/{provider}
    API->>API: Verify HMAC, ignore duplicate event ids
```

Typical lifecycle:

1. **Create** — persist `Pending`, authorize with the selected provider, optionally capture in the same request (`captureImmediately`, default `true`).
2. **Capture** — `POST /api/payments/{id}/capture` for a previously authorized payment.
3. **Refund** — full refund when `amount` is omitted, otherwise a partial refund until the captured amount is exhausted.
4. **Webhook** — processors can confirm capture or failure asynchronously. Signatures are HMAC-SHA256 of the raw body.
5. **Query** — get one payment or list with status/method filters and paging.

Sandbox decline rules (no real cards or wallets):

- Card token `tok_decline` or wallet token `wallet_decline`
- Amount `13.13`

Any other token succeeds.

## Design decisions

### Provider strategy

`IPaymentProvider` is the anti-corruption boundary. `FakeCardProvider` and `FakeWalletProvider` implement it and are selected by `IPaymentProviderResolver` from `PaymentMethod`. Application handlers never branch on processor HTTP contracts. Adding a third sandbox means registering another strategy, not editing capture/refund rules.

### Outbox and inbox

Publishing to RabbitMQ in the same request that updates PostgreSQL creates a dual-write hazard: the payment can commit while the broker publish fails, or the reverse. MassTransit’s EF Core **bus outbox** writes `PaymentCompleted`, `PaymentFailed`, and `PaymentRefunded` into outbox tables in the same `SaveChanges` as the payment. A background dispatcher publishes them after commit.

Consumers run with the **inbox**. Duplicate broker deliveries are recorded and skipped, so the sample `PaymentCompleted` / `PaymentFailed` / `PaymentRefunded` consumers can write `payment_event_logs` once per message.

### Idempotency

Create payment accepts `Idempotency-Key`. The first request stores a hash of the canonical payload and the response. A retry with the same key and body returns the original payment instead of charging again. The same key with a different body is a `409 Conflict`. Webhooks are idempotent on `(provider, eventId)`. Capture of an already captured payment is a no-op.

### Resilience on processor HTTP

Sandbox calls use `IHttpClientFactory` typed clients (`CardSandboxClient`, `WalletSandboxClient`) with Polly retry (transient 5xx / network) and a circuit breaker. Business declines are HTTP 200 with `succeeded: false`, so they are not retried as transport failures.

### Why PostgreSQL

PostgreSQL is the store for payments, refunds, idempotency records, webhook receipts, MassTransit outbox/inbox tables, and consumer logs. EF Core migrations create the schema on API startup.

## Endpoints

| Method | Path | Description |
| --- | --- | --- |
| `POST` | `/api/payments` | Create a payment. Optional `Idempotency-Key` header. |
| `GET` | `/api/payments/{id}` | Get payment status and refunds. |
| `GET` | `/api/payments` | List payments. Query: `status`, `method`, `page`, `pageSize`. |
| `POST` | `/api/payments/{id}/capture` | Capture an authorized payment. |
| `POST` | `/api/payments/{id}/refund` | Refund a captured payment. Body `{ "amount": 5.00 }` or `{}` for full refund. |
| `POST` | `/api/webhooks/{provider}` | Provider callback. Header `X-Webhook-Signature: sha256=<hex>`. |
| `POST` | `/sandbox/card/authorize` | Simulated card processor (also capture/refund). |
| `POST` | `/sandbox/wallet/authorize` | Simulated wallet processor (also capture/refund). |
| `GET` | `/health` | Liveness/readiness: PostgreSQL and RabbitMQ. |
| `GET` | `/swagger` | OpenAPI UI. |

### Create payment example

```bash
curl -X POST http://localhost:8080/api/payments \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: order-1001" \
  -d '{
    "merchantReference": "ORD-1001",
    "amount": 49.99,
    "currency": "USD",
    "method": "Card",
    "paymentToken": "tok_visa",
    "customerEmail": "buyer@example.com",
    "captureImmediately": true
  }'
```

### Webhook signature

```text
X-Webhook-Signature: sha256=<HMACSHA256(secret, rawBody) as lowercase hex>
```

Sandbox secrets (local/demo only):

- Card / `FakeCard`: `sandbox-card-webhook-secret`
- Wallet / `FakeWallet`: `sandbox-wallet-webhook-secret`

Example body:

```json
{
  "eventId": "evt_01",
  "eventType": "payment.captured",
  "paymentId": "00000000-0000-0000-0000-000000000000",
  "providerTransactionId": "card_...",
  "status": "captured"
}
```

Supported `eventType` values: `payment.authorized`, `payment.captured`, `payment.completed`, `payment.failed`.

## Run with Docker Compose

Requirements: Docker and Docker Compose.

```bash
docker compose up --build
```

| Service | URL |
| --- | --- |
| API / Swagger | http://localhost:8080/swagger |
| Health | http://localhost:8080/health |
| RabbitMQ management | http://localhost:15672 (guest / guest) |
| PostgreSQL | localhost:5432 (postgres / postgres) |

The API applies EF Core migrations on startup.

Stop the stack:

```bash
docker compose down
```

## Run locally without the API container

Start dependencies:

```bash
docker compose up postgres rabbitmq
```

Then:

```bash
dotnet restore
dotnet run --project src/PaymentGateway.Api
```

The Development profile listens on http://localhost:5080. Sandbox base URLs in `appsettings.json` point at that address so the API can call its own processor stubs.

## Tests

Unit tests do not need Docker. Integration tests start PostgreSQL and RabbitMQ with Testcontainers, so Docker must be running.

```bash
dotnet test PaymentGateway.sln
```

Or separately:

```bash
dotnet test tests/PaymentGateway.UnitTests
dotnet test tests/PaymentGateway.IntegrationTests
```

## EF Core migrations

Migrations live in `src/PaymentGateway.Infrastructure/Persistence/Migrations`. To add another:

```bash
dotnet tool install --global dotnet-ef --version 8.0.11
dotnet ef migrations add <Name> \
  --project src/PaymentGateway.Infrastructure \
  --startup-project src/PaymentGateway.Api \
  --output-dir Persistence/Migrations
```

## Tech stack

- .NET 8, ASP.NET Core, C#
- Clean Architecture, CQRS, MediatR
- FluentValidation
- EF Core 8 + PostgreSQL
- MassTransit 8 + RabbitMQ, transactional outbox and inbox
- `IHttpClientFactory` typed clients, Polly retry and circuit breaker
- HMAC webhook verification
- Serilog structured logging
- Health checks, Swagger / OpenAPI, ProblemDetails
- xUnit, FluentAssertions, NSubstitute
- Testcontainers, Docker Compose
- GitHub Actions

## License

MIT — see [LICENSE](LICENSE). Copyright (c) 2026 Mohamed Ibrahim.
