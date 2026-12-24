## Ticket

Closes #<!-- issue number --> (PAY-<!-- n -->)

## What changed

<!-- 2 to 4 bullets. What and why, not how. -->

-

## How I tested it

<!-- Commands you ran, tests you added, what you checked by hand. -->

-

## Distributed-systems check

- [ ] Writes that move money are idempotent (an idempotency key, or a safe retry)
- [ ] Events go through the outbox, not a direct publish after commit
- [ ] Consumers handle duplicate and out-of-order messages
- [ ] Failure paths are handled (timeouts, retries, compensation)
- [ ] No service reads another service's database

## Checklist

- [ ] Acceptance criteria in the ticket are met
- [ ] Tests added or updated, and CI is green
- [ ] No secrets, passwords or connection strings committed
- [ ] Docs and ADRs updated if the design changed
