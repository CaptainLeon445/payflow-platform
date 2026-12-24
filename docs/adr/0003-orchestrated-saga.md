# ADR 0003: Orchestrated saga for transfers across services

**Status:** Accepted, December 24, 2026

## Context

A payment touches payments_db (the payment record) and wallet_db (the money). There is no transaction that spans both. We need a way to finish the workflow or undo it cleanly.

The two options are choreography (each service reacts to events, with no central coordinator) and orchestration (one service drives the steps and stores the state).

## Decision

payments-service orchestrates the transfer saga. It stores the saga state in payments_db and sends commands to wallet-service: reserve funds, commit the transfer, release funds. Every step has a compensating action, and every step has a timeout.

## Consequences

- **Good:** the whole flow is in one place, easy to read, test, and debug. The state survives restarts.
- **Cost:** payments-service becomes a coordinator that wallet-service depends on for these flows. We keep it thin: it only tracks state and sends commands.
- **Note:** for this flow the system is eventually consistent. A payment can be `pending` for a short time, and clients must be able to handle that state.
