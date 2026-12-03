# ADR-0006 – Simulated external systems

**Status:** Accepted

## Decision
All external systems are simulated by the separate `mock-services` container. The platform calls it through the same provider
interfaces a production adapter would implement; the simulator answers through **HMAC-SHA256 signed webhooks** (timestamped, 5 min
replay window) which the platform verifies and deduplicates. Behaviour per provider is switchable (Success, Reject, Delay,
TemporaryFailure, PermanentFailure, auto-respond). The Integration Simulator UI only asks the simulated systems to emit events —
it never manipulates platform state directly.

## Consequences
+ Evaluators observe real asynchronous behaviour: retries, dead letters, duplicates, delays.
− No claim of connectivity with any government or commercial system.
