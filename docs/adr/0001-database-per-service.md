# ADR 0001: One database per service

**Status:** Accepted, December 24, 2026

## Context

We are building wallets, payments, and notifications as separate services. They could share one PostgreSQL database, or each could own its own.

## Decision

Each service owns its own database (`wallet_db`, `payments_db`, `notify_db`). No service reads or writes another service's tables. Data crosses service boundaries only through APIs and events.

## Consequences

- **Good:** services deploy, scale, and change their schemas independently. A slow notification query can't lock ledger tables.
- **Cost:** no joins or transactions across services. Workflows that span services need a saga (ADR 0003), and some data is duplicated as read models.
- **Cost:** more infrastructure to run locally. Docker Compose starts three Postgres containers.
