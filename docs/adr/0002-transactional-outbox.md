# ADR 0002: Publish events with a transactional outbox

**Status:** Accepted, December 24, 2026

## Context

When a transfer commits, other services must hear about it. Writing to the database and then publishing to RabbitMQ are two separate operations. If the process crashes between them, the event is lost, or it's published for a change that was rolled back.

## Decision

Each service writes its events to an `outbox` table in the same database transaction as the business change. A background publisher sends unsent rows to RabbitMQ and marks them sent. Consumers record processed `eventId`s in an `inbox` table and skip duplicates.

## Consequences

- **Good:** no event is lost, and no event is sent for a change that didn't commit.
- **Cost:** delivery is at least once, not exactly once, so every consumer must be idempotent.
- **Cost:** events arrive with a small delay (the publisher's polling interval, 1 second by default).
