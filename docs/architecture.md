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
| Reading your own balance after a transfer | **Strong** (read from the primary, never the cache) | A user who just paid must see the new balance. |
| Balance shown to others, dashboards | **Eventual**, at most 5 s stale (gateway cache) | Cheap reads; a few seconds of lag is acceptable. |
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

**Lock order.** A transfer locks both wallets in ascending ID order, whichever is the payer. Otherwise A→B and B→A running together could each hold one lock and wait for the other (a deadlock). PostgreSQL errors `40P01` (deadlock) and `40001` (serialization failure) are retried up to 3 times with backoff.

**Holds.** Reserved money lives in a `reservations` table: `id, wallet_id, amount, status (reserved | committed | released), expires_at`. A wallet's **available** balance is its balance minus active holds. A reservation is checked against the available balance, under the same row lock, so two payments can't reserve the same money. `committed` and `released` are final: a release after a commit is rejected, and the reverse too.

**How money first enters.** Every journal entry sums to zero, so money can't appear from nowhere. Deposits post against a **funding (settlement) account** that represents money held at the bank or payment provider: funding −X, wallet +X. That account is allowed to go negative, and its balance always equals minus the total held in customer wallets, which makes reconciliation a single query.

Amounts are stored as **integers in minor units** (kobo), never as floats.

### 4.2 Idempotency keys

Clients send an `Idempotency-Key` header on every POST that moves money. The service stores the key with the request hash and the response:

- Same key, same body: return the stored response without processing it again.
- Same key, different body: `422 Unprocessable Entity`.
- Key still in progress: `409 Conflict`.

**No stuck keys.** In wallet-service, the key, the ledger change and the stored response are written in **one database transaction**. If the process crashes, all three roll back together, so the client's retry starts fresh. Where the work can't share a transaction (a call to another service), an `in_progress` key older than 60 seconds can be taken over by the next retry.

**Scope and lifetime.** A key is unique per client and endpoint, `(client_id, endpoint, key)`, and is kept for 24 hours.

### 4.3 Transactional outbox

A service must not write to its database and then publish to RabbitMQ as two separate steps, because a crash between them loses the event. Instead, it writes the event to an `outbox` table **in the same transaction** as the business change. A background publisher reads unsent rows, publishes them, and marks them sent. Delivery is at least once, so consumers must be idempotent: they store processed message IDs in an `inbox` table.

### 4.4 Transfer saga (payments-service, orchestrated)

```
PaymentRequested → ReserveFunds (wallet) → FundsReserved → CommitTransfer (wallet) → PaymentCompleted
                                    ↘ FundsReservationFailed → PaymentFailed
                     (timeout or failure after reservation) → ReleaseFunds → PaymentFailed
```

Each step has a compensating action. The saga state is stored in `payments_db`, so it survives restarts.

**A timeout means "unknown", not "failed".** If `CommitTransfer` times out, the commit may have happened and only the reply was lost. Before failing a payment, the saga asks wallet-service for the reservation's status (`GET /reservations/{id}`) and acts on the answer: committed means the payment completes, released or reserved means it can be released. wallet-service owns the reservation state, so it rejects a release after a commit.

**Late and replayed replies.** Every saga handler first checks the saga's current state. A reply that no longer applies, such as `FundsReserved` arriving after the saga already timed out and released, is logged, counted and ignored. If the funds are still held, the saga releases them.

### 4.5 Retries and dead letters

- HTTP calls: retry with exponential backoff and jitter (Polly), only for idempotent requests, plus a circuit breaker.
- Consumers: 3 attempts, then the message goes to a dead-letter queue (`payflow.dlq`), where it can be inspected and replayed.
- A non-empty DLQ raises an alert (a metric with an alert rule, on day 5). Replays go back through the normal handlers, so the saga state checks above apply.

### 4.6 Edge concerns (api-gateway)

- JWT validation at the gateway. Services also check the scopes they need.
- Rate limiting per client in Redis (token bucket).
- Read-through cache for balance lookups by **other** parties, with a 5-second TTL and invalidation on `transfer.completed` events. A user's own balance is never served from the cache (see section 3).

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
