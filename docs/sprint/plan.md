# Sprint plan: December 25 to 31, 2026

**Team:** Christopher (backend engineer), Claude (tech lead and reviewer).
**Goal:** a working payments platform built as microservices: wallets with a double-entry ledger, payments with a saga, events over RabbitMQ through an outbox, a gateway with auth, rate limits and caching, and Kubernetes manifests.

Every day starts with a standup (voice note by 7:00 am) and ends with a PR review (8:00 pm, Lagos time).

## Day 1, Fri Dec 25: Wallet service

### PAY-1: Wallet service skeleton and health checks (about 1.5 h)

Create `services/wallet-service` as an ASP.NET Core 8 Web API.

**Acceptance criteria**

- Solution `services/wallet-service/WalletService.sln` with projects `src/Wallet.Api` and `tests/Wallet.Tests` (xUnit).
- EF Core with Npgsql, reading `ConnectionStrings:WalletDb` from configuration. No connection string with a password in `appsettings.json`: use environment variables or user secrets.
- `GET /health/live` returns 200 whenever the process is up. `GET /health/ready` returns 200 only when the database is reachable, else 503.
- Structured logging, with a correlation ID read from the `X-Correlation-Id` header (or a new one created) and echoed in the response.
- `dotnet test` passes locally and in CI.

**Hints:** `AddHealthChecks().AddNpgSql(...)`; tag the database check as `ready` and map the two endpoints with predicates. Interviewers ask why liveness and readiness differ. Be ready to answer.

### PAY-2: Create a wallet and get its balance (about 2 h)

**Acceptance criteria**

- `POST /wallets` with `{ "ownerId": "string", "currency": "NGN" }` returns `201 Created` with a `Location` header and `{ id, ownerId, currency, balance: 0, createdAt }`.
- Only `NGN` and `USD` are accepted, else `400` with a ProblemDetails body.
- One wallet per owner per currency: a duplicate returns `409 Conflict`. Enforce it with a unique index, not just a check in code (two requests can race).
- `GET /wallets/{id}` returns the wallet, or `404`.
- Money is stored as `bigint` minor units (kobo or cents). No `decimal` or `double` columns for amounts.
- An EF migration creates the `wallets` table.
- Tests cover: create succeeds, invalid currency, duplicate wallet, not found.

**Hints:** catch the unique-violation `PostgresException` (SQLSTATE 23505) and map it to 409.

### PAY-3: Review the architecture PR (about 30 min)

Read the PR that adds `docs/architecture.md` and the ADRs. Leave **at least 5 review comments** on the PR itself: questions, risks, or things you'd change. At least 2 must be about consistency or failure handling.

**Why:** in a real team you'd review a design before building it, and reading other people's designs is half the job.

## Later days (tickets are written each evening after review)

| Day | Focus | Tickets |
|---|---|---|
| 2, Sat Dec 26 | Ledger | PAY-4 double-entry ledger tables · PAY-5 transfer in 1 transaction, row locks, strong consistency · PAY-6 idempotency keys |
| 3, Sun Dec 27 | Payments and events | PAY-7 payments service with its own database · PAY-8 outbox table and publisher to RabbitMQ · PAY-9 notification consumer with an inbox (eventual consistency) |
| 4, Mon Dec 28 | Saga and failures | PAY-10 transfer saga with compensation · PAY-11 retries with backoff and a circuit breaker · PAY-12 dead-letter queue and replay |
| 5, Tue Dec 29 | Gateway | PAY-13 gateway with JWT auth · PAY-14 rate limiting per client · PAY-15 Redis cache and distributed tracing |
| 6, Wed Dec 30 | Kubernetes | PAY-16 deployments and services · PAY-17 ingress, ConfigMaps, Secrets · PAY-18 autoscaling and notes for AKS |
| 7, Thu Dec 31 | Ship | PAY-19 hardening and failure tests · PAY-20 docs and demo walkthrough · PAY-21 retrospective and CV write-up |
