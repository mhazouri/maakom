# ADR-0003 – Separate coordinated state machines

**Status:** Accepted

## Decision
An emergency case carries six independent lifecycles — case, coverage verification, insurance referral, GOP, treatment and medical
evacuation — each validated by an explicit transition table (`CaseStateMachines`). Aggregates expose intent-revealing methods;
`CaseWorkflowManager` records each transition (machine, from, to, actor, reason, correlation id, timestamp) and the visibility-scoped
timeline. Urgent treatment and evacuation can progress while coverage is pending or under exceptional review; a coverage period
ending never closes a case.

## Consequences
+ Precise reporting (e.g. "awaiting GOP" independent of case status); invalid transitions are impossible (HTTP 409).
− UI must present several statuses; `allowedActions` on the case DTO keeps clients simple.
