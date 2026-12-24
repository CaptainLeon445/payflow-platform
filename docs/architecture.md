# PayFlow architecture

## 1. Goal

Move money between wallets safely, as a real fintech does. That means three things:

- Never create or lose money. Every movement is recorded twice in a ledger (debit and credit), and the sums always balance.
- Never apply the same request twice. Retries happen all the time: clients time out, queues redeliver. Every write that moves money takes an idempotency key.
- Keep working when one part fails. Services are separate processes with separate databases, so a failure in notifications must never block a transfer.

## 2. Services and data ownership

```
                ┌────────────────┐
  client ─────▶ │  api-gateway   │  JWT auth, rate limits (Redis), routing
                └──────┬─────────┘
          HTTP         │          HTTP
       ┌───────────────┴───────────────┐
       ▼                               ▼
┌──────────────┐                ┌────────────────┐
│ wallet-svc   │◀──── HTTP ─────│ payments-svc   │
│ wallet_db    │                │ payments_db    │
│ (ledger)     │                │ (outbox, saga) │
└──────┬───────┘                └──────┬─────────┘
       │ outbox → RabbitMQ             │ outbox → RabbitMQ
       ▼                               ▼
   ┌──────────────── RabbitMQ (topic exchange: payflow.events) ───────────────┐
   └────────────────────────────────────┬─────────────────────────────────────┘
                                        ▼
                              ┌──────────────────┐
                              │ notification-svc │
                              │ notify_db        │
                              └──────────────────┘
```

**Database per service.** Each service owns its schema. Another service can only get that data through the owner's API or its events. This keeps services independently deployable, at the price of no cross-service joins and no cross-service transactions.

## 3. Consistency: where strong, where eventual

| Operation | Model | Why |
|---|---|---|
| Debit and credit inside one wallet_db | **Strong** (one ACID transaction) | A balance must never be wrong, even briefly. |
| Reading your own balance after a transfer | **Strong** (read from the primary) | A user who just paid must see the new balance. |
| A payment moving from `pending` to `completed` across services | **Eventual** (saga) | It spans two databases, so no single transaction can cover it. |
| Notifications, reporting | **Eventual** (events) | A late email is fine. A blocked transfer is not. |

**CAP in practice.** During a network split we choose consistency over availability for the ledger: a transfer is refused rather than recorded twice. Notifications choose availability: they catch up later.

## 4. Key patterns

### 4.1 Double-entry ledger (wallet-service)

Every transfer writes one `journal_entry` with at least two `ledger_lines`, which must sum to zero:

| account | amount (kobo) |
|---|---|
| wallet A | -50,000 |
| wallet B | +50,000 |

A wallet's balance is the sum of its ledger lines. We also keep a cached `balance` column, updated in the same transaction, with row locking (`SELECT ... FOR UPDATE`) so two concurrent transfers can't overspend.

Amounts are stored as **integers in minor units** (kobo), never as floats.

### 4.2 Idempotency keys

Clients send an `Idempotency-Key` header on every POST that moves money. The service stores the key with the request hash and the response:

- Same key, same body: return the stored response without processing it again.
- Same key, different body: `422 Unprocessable Entity`.
- Key still in progress: `409 Conflict`.

### 4.3 Transactional outbox

A service must not write to its database and then publish to RabbitMQ as two separate steps, because a crash between them loses the event. Instead, it writes the event to an `outbox` table **in the same transaction** as the business change. A background publisher reads unsent rows, publishes them, and marks them sent. Delivery is at least once, so consumers must be idempotent: they store processed message IDs in an `inbox` table.

### 4.4 Transfer saga (payments-service, orchestrated)

```
PaymentRequested → ReserveFunds (wallet) → FundsReserved → CommitTransfer (wallet) → PaymentCompleted
                                    ↘ FundsReservationFailed → PaymentFailed
                     (timeout or failure after reservation) → ReleaseFunds → PaymentFailed
```

Each step has a compensating action. The saga state is stored in `payments_db`, so it survives restarts.

### 4.5 Retries and dead letters

- HTTP calls: retry with exponential backoff and jitter (Polly), only for idempotent requests, plus a circuit breaker.
- Consumers: 3 attempts, then the message goes to a dead-letter queue (`payflow.dlq`), where it can be inspected and replayed.

### 4.6 Edge concerns (api-gateway)

- JWT validation at the gateway. Services also check the scopes they need.
- Rate limiting per client in Redis (token bucket).
- Read-through cache for balance lookups, with a short TTL, invalidated by `TransferCompleted` events.

### 4.7 Observability

- A correlation ID is created at the gateway and passed through HTTP headers and message headers.
- OpenTelemetry traces across services, structured JSON logs, and `/health/live` and `/health/ready` on every service.

## 5. Events (v1)

| Event | Producer | Consumers |
|---|---|---|
| `wallet.created` | wallet | notification |
| `funds.reserved` / `funds.reservation_failed` | wallet | payments |
| `transfer.completed` | wallet | payments, notification, gateway cache |
| `payment.completed` / `payment.failed` | payments | notification |

Every event carries `eventId`, `type`, `occurredAt`, `correlationId`, `version`, and `data`.

## 6. Deployment

- **Local:** Docker Compose (this repo).
- **Kubernetes** (sprint day 6): one Deployment and Service per service, Ingress for the gateway, ConfigMaps and Secrets, a HorizontalPodAutoscaler for the gateway and payments, and readiness probes tied to `/health/ready`.
- **Azure mapping** (notes only): AKS, Azure Database for PostgreSQL, Azure Service Bus in place of RabbitMQ, Azure Cache for Redis, Key Vault for secrets.
