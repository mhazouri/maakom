# ADR-0004 – Transactional outbox and inbox

**Status:** Accepted

## Decision
`OutboxMessage` rows are written in the business transaction; the `OutboxWorker` (worker container, Redis lock) dispatches them to
provider adapters with the outbox id as idempotency key, exponential backoff (5 s → 10 min, 6 retries) and dead-lettering with an
operations alert. `InboxMessage (Source, MessageId)` has a unique index: inbound webhooks/border events and completed outbox handlers
are recorded so redeliveries have no effect. Background reference enrichment uses conditional column updates so it never causes
optimistic-concurrency conflicts with users.

We did not use ABP's distributed event bus boxes because no message broker is part of the MVP and explicit tables make the
behaviour observable in the simulator (outbox list, retry button, integration event log).
