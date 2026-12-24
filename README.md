# PayFlow Platform

A payments platform built as real microservices: wallets, a double-entry ledger, payments, and notifications. It's a team training project, run like a sprint at a fintech company: tickets, branches, pull requests, code review, and continuous integration.

**Sprint:** December 25 to 31, 2026.

## Services

| Service | Stack | Database | Consistency | Owns |
|---|---|---|---|---|
| `api-gateway` | ASP.NET Core (YARP) | none (Redis for rate limits and cache) | none | Routing, JWT auth, rate limiting |
| `wallet-service` | ASP.NET Core 8, EF Core | PostgreSQL `wallet_db` | Strong | Wallets, balances, double-entry ledger, transfers |
| `payments-service` | ASP.NET Core 8, EF Core | PostgreSQL `payments_db` | Strong locally, eventual across services | Payment intents, idempotency, outbox, transfer saga |
| `notification-service` | Node.js 20, NestJS | PostgreSQL `notify_db` | Eventual | Emails and SMS from events (stubbed) |

The services talk to each other through **RabbitMQ** (events) and HTTP (queries). No service reads another service's database.

See [docs/architecture.md](docs/architecture.md) for the full design, and [docs/adr](docs/adr) for the decisions behind it.

## Run it locally

```bash
docker compose up -d          # Postgres x3, RabbitMQ, Redis
dotnet run --project services/wallet-service/src/Wallet.Api
```

| Tool | Address |
|---|---|
| RabbitMQ management | http://localhost:15672 (guest / guest) |
| wallet_db | localhost:5433 |
| payments_db | localhost:5434 |
| notify_db | localhost:5435 |
| Redis | localhost:6379 |

## How we work

- **Tickets** are GitHub Issues named `PAY-n`, each with acceptance criteria. See [docs/sprint/plan.md](docs/sprint/plan.md).
- **Branches:** `feature/PAY-n-short-name`, branched from `main`.
- **Commits:** [Conventional Commits](https://www.conventionalcommits.org), for example `feat(wallet): add create-wallet endpoint (PAY-2)`.
- **Pull requests:** one ticket per PR, using the PR template. CI must pass. At least one approval before merge. Squash merge.
- **Standup:** every morning by 7:00 am (Lagos): yesterday, today, blockers.
- **Review:** every evening at 8:00 pm (Lagos).
- **Definition of done:** code and tests merged, CI green, docs updated, acceptance criteria met.
