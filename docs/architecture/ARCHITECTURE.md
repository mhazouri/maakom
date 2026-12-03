# MA'AKOM – High-Level Architecture

> Demonstration of a proposed national programme. Synthetic data only; no real government or insurer connectivity.

## 1. Context

```mermaid
flowchart LR
    citizen([Citizen abroad<br/>Flutter app / web]) -->|SOS, chat, documents| platform
    family([Authorised family member]) -->|follow case| platform
    noc([National Operations Centre<br/>Riyadh]) -->|case management| platform
    insurer([Insurance company /<br/>assistance provider]) -->|referrals, GOP, evacuation| platform
    embassy([Embassy / consulate]) -->|register & follow cases| platform
    gov([Governance / Insurance Authority]) -->|dashboards, approvals, reports| platform
    admin([System administrator]) -->|configuration, simulator| platform
    platform[[MA'AKOM platform]]
    platform <-->|signed webhooks / REST<br/>SIMULATED| ext[(Border control · Nafath-style identity ·<br/>Insurer systems · Hospitals · Evacuation providers ·<br/>SMS / WhatsApp / e-mail / push gateways)]
```

## 2. Containers (Docker Compose deployment)

```mermaid
flowchart TB
    browser[Browser / mobile app] -->|HTTP :8080| proxy[nginx reverse proxy<br/>single origin]
    proxy -->|/portal/| portal[Angular portal<br/>static nginx]
    proxy -->|/citizen/| citizen[Flutter Web<br/>static nginx]
    proxy -->|/api /connect /Account /signalr-hubs /swagger /health /| api[MA'AKOM API<br/>ASP.NET Core 10 + ABP 10.7<br/>OpenIddict · SignalR · REST]
    worker[Worker<br/>same image, background workers] --> pg
    api --> pg[(PostgreSQL 17 + PostGIS)]
    api --> redis[(Redis 7<br/>cache · locks · SignalR backplane · DP keys)]
    worker --> redis
    api --> minio[(MinIO<br/>documents, voice, GOP PDFs)]
    worker --> minio
    worker -->|outbound adapters<br/>idempotency keys| mock[mock-services<br/>simulated external systems]
    mock -->|HMAC-signed webhooks| api
    migrator[Migrator<br/>EF migrations + seed] --> pg
```

| Container | Responsibility |
|---|---|
| `proxy` | Single public origin, WebSocket upgrade for SignalR, path routing; TLS termination in production |
| `api` | REST API (ABP auto API controllers), OpenID Connect server (OpenIddict), sign-in page, evaluation landing page, SignalR hub, webhooks |
| `worker` | Same image with `Maakom__RunBackgroundWorkers=true`: outbox dispatcher, SLA engine, notification delivery, crash-confirmation timeout, GOP expiry, data-retention |
| `migrator` | Applies EF Core migrations and seeds reference + demonstration data; `reset-demo` command (demo only) |
| `mock-services` | Simulated border control, Nafath-style identity, insurers, assistance providers, hospitals, evacuation providers, messaging gateways |
| `portal` / `citizen` | Static Angular and Flutter Web builds |
| `postgres`, `redis`, `minio` | Persistence, cache/locks/backplane, object storage |

## 3. Modular monolith

The backend is one deployable with clear module boundaries (namespaces inside ABP's DDD layers). Modules communicate through
domain services and events; integration side effects go through the transactional outbox. This keeps a later extraction into
services possible without paying the operational cost of microservices in the MVP (see ADR-0002).

| # | Module | Main types (backend/src) |
|---|---|---|
| 1 | Identity & access | ABP Identity, OpenIddict, `Security/ActorScopeProvider`, `CaseAccessPolicy`, permission matrix |
| 2 | Organisations & jurisdictions | `Organizations/Organization`, `Jurisdiction`, `OrganizationMember` |
| 3 | Beneficiaries | `Citizens/Citizen`, `Dependent`, `EmergencyContact`, `CitizenDevice`, `CitizenAppService` |
| 4 | Travel | `Travel/TravelRecord`, `BorderCrossingEvent` |
| 5 | Insurance & coverage | `Insurance/*` (`InsuranceCompany`, `InsurancePolicy`, benefits/exclusions, `CitizenCoverage`, `CoverageManager`) |
| 6 | Emergency case management | `Cases/EmergencyCase`, `CaseIntakeService`, `CaseAppService`, `CaseOperationsAppService` |
| 7 | Assignment & workflow | `CaseStateMachines`, `CaseWorkflowManager`, `StateTransition`, `CaseAssignment` |
| 8 | Hospitals | `Hospitals/Hospital` (PostGIS), `HospitalAdmission`, nearest-hospital query |
| 9 | Guarantee of Payment | `Gop/GuaranteeOfPayment`, `GopDocumentService` (watermarked PDF) |
| 10 | Medical evacuation | `Evacuation/MedicalEvacuation`, `EvacuationSegment`, `MedicalClearance`, `TransportProvider` |
| 11 | Embassy & consular | `Embassies/Embassy`, `ConsularAssistanceRecord`, `EmbassyAppService` |
| 12 | Communication | `Communication/Conversation`, `Message`, `MessagingAppService`, SignalR `CaseHub` |
| 13 | Notifications | `Notifications/*` (templates, in-app, external deliveries), `NotificationManager` |
| 14 | Documents | `Documents/Attachment`, `DocumentAppService` (validation, MinIO) |
| 15 | SLA & escalation | `Sla/SlaPolicy`, `SlaInstance`, `Escalation`, `SlaManager`, `SlaWorker` |
| 16 | Exceptional approvals | `Exceptional/ExceptionalCoverageRequest`, `ExceptionalCoverageAppService` |
| 17 | Integration management | `Integration/OutboxMessage`, `InboxMessage`, `IntegrationEvent`, `OutboxDispatcher`, `InboundIntegrationService`, `integrations/*` |
| 18 | Reporting & analytics | `Reporting/DashboardAppService`, `GovernanceAppService` (CSV/PDF) |
| 19 | Audit & governance | `Audit/AuditTrailEntry`, `AuditTrail`, ABP audit log |

Layers (ABP): `Domain.Shared` (enums, constants, localisation) → `Domain` (aggregates, state machines, domain services) →
`Application.Contracts` (DTOs, permissions) → `Application` (use cases, authorisation, seeding) → `EntityFrameworkCore`
(DbContext, mappings, migrations) → `HttpApi.Host` (hosting, auth server, SignalR, webhooks, pages).
Integration contracts live in `backend/integrations/Maakom.Integrations.Abstractions` (no platform dependencies); demonstration
adapters in `Maakom.Integrations.Mock`.

## 4. Key runtime flows

### SOS submission (idempotent, durable before acknowledgement)

```mermaid
sequenceDiagram
    participant App as Citizen app
    participant API as API (CaseIntakeService)
    participant DB as PostgreSQL
    participant Hub as SignalR (Redis backplane)
    participant Ops as Operations portal
    App->>App: persist pending request locally (clientRequestId)
    App->>API: POST /api/app/case/sos {clientRequestId,...}
    API->>API: distributed lock (user, clientRequestId)
    API->>DB: existing case for (user, clientRequestId)? → return it (wasDuplicateSubmission)
    API->>DB: BEGIN; insert case + location + timeline + SLA clocks + notifications; COMMIT
    API-->>App: 200 {caseId, referenceNumber, local emergency number}
    API--)Hub: caseChanged {isNew} (after commit)
    Hub--)Ops: live inbox update (no refresh)
    App->>App: mark request delivered, open active case
```

### Outbound integration (transactional outbox) and inbound webhook (inbox)

```mermaid
sequenceDiagram
    participant Ops as Operations officer
    participant API
    participant DB as PostgreSQL
    participant W as Worker (OutboxDispatcher)
    participant Ins as Insurer system (simulated)
    Ops->>API: refer-to-insurer
    API->>DB: update case + insert OutboxMessage (same transaction)
    W->>DB: fetch due messages
    W->>Ins: POST referral (Idempotency-Key = outbox id)
    alt success
        Ins-->>W: 202 {externalReference}
        W->>DB: mark processed + inbox(handler) + IntegrationEvent
    else temporary failure
        W->>DB: attempts++, NextAttemptAt = backoff (5s…10min)
    else permanent failure / retries exhausted
        W->>DB: dead-letter + IntegrationFailure timeline + notify supervisors
    end
    Ins->>API: POST /api/integrations/webhooks/insurers/{code} (HMAC signature, timestamp)
    API->>API: verify signature + replay window
    API->>DB: inbox(source,eventId) unique → apply referral transition once
```

## 5. Cross-cutting concerns

- **Authorisation**: permission per action (ABP permission system, seeded least-privilege matrix) **and** resource scope per case
  (`CaseAccessPolicy`: citizen ownership/family grants, insurer of referral, assistance provider, embassy jurisdiction). Out-of-scope
  cases return 404. Bearer tokens only for APIs (policy scheme); the sign-in cookie is path-scoped to `/connect`.
- **Consistency**: per-request unit of work; optimistic concurrency (ABP concurrency stamps → 409); state machines validate every
  transition; transition history with actor, reason and correlation id; background enrichment writes do not bump concurrency stamps.
- **Reliability**: outbox/inbox, idempotency keys, distributed locks for workers (Redis), restart-safe persistent SLA clocks, signing
  keys and data-protection keys persisted.
- **Real time**: SignalR hub with server-computed groups; Redis backplane so worker-originated events reach API connections.
- **Observability**: Serilog structured JSON logs with sensitive-property redaction, correlation ids (`X-Correlation-Id`),
  OpenTelemetry traces/metrics (OTLP exporter enabled by `OTEL_EXPORTER_OTLP_ENDPOINT`), health endpoints `/health/live`, `/health/ready`.
- **Internationalisation**: Arabic/English everywhere; backend error messages localised via `Accept-Language`.

## 6. Technology versions (pinned)

| Component | Version |
|---|---|
| .NET SDK / runtime | 10.0.302 / 10.0 (LTS) |
| ABP Framework (open-source modules) | 10.7.1 |
| EF Core / Npgsql | 10.0.15 / 10.0.4 (+ NetTopologySuite) |
| PostgreSQL / PostGIS | 17 / 3.7 (`postgis/postgis:17-3.7-alpine`) |
| Redis | 7 (alpine) |
| MinIO | RELEASE.2025-09-07T16-13-09Z |
| OpenIddict | via ABP 10.7.1 |
| Angular | 22.x (see `web/maakom_portal/package.json`) |
| Flutter / Dart | 3.41.6 / 3.11.4 |
| Playwright | 1.64.0 |
| nginx | `nginxinc/nginx-unprivileged:1.29-alpine` |

See also: [Domain model](DOMAIN_MODEL.md), [Integration architecture](INTEGRATION_ARCHITECTURE.md), [ADRs](adr/),
[Workflows](../business/WORKFLOWS.md), [Security architecture](../security/SECURITY_ARCHITECTURE.md).
