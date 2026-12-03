# ADR-0002 – Modular monolith

**Status:** Accepted

## Context
19 business modules are required, with boundaries suitable for future extraction, but Kubernetes/Kafka/microservices are explicitly
out of scope for the MVP.

## Decision
One deployable (API image, also run as the worker) with modules as namespaces inside ABP's DDD layers (see ARCHITECTURE §3).
Cross-module coordination goes through domain services (`CaseWorkflowManager`, `SlaManager`, `NotificationManager`,
`CoverageManager`) and post-commit local events; external side effects go through the outbox. Integration contracts are a separate
project with no platform dependencies.

## Consequences
+ Simple deployment and transactions; easy local evaluation.
− Module boundaries are enforced by convention and reviews, not by separate assemblies. Extraction path: move a module's namespace
  into its own ABP module/project, replace in-process calls with outbox events.
