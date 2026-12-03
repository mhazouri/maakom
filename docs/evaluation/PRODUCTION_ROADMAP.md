# Production Readiness Roadmap (proposal)

The evaluation deployment is a single-host Docker Compose stack. It is **not** highly available and must not be represented as
production grade. This roadmap lists what a national 24/7 emergency service would require.

## Phase 1 – Foundations (0–3 months)
- Formal requirements, DPIA, PDPL legal review, data-classification and hosting decision (in-Kingdom cloud region or government data centre).
- Security architecture approval (NCA ECC/CCC gap assessment), threat modelling, secure SDLC (SAST, DAST, dependency/container scanning, signed images).
- Real identity integration (Nafath) behind `IIdentityVerificationProvider`; staff SSO (government IdP) with MFA.
- Partner onboarding model: data-sharing agreements, API standards (OAuth client credentials / mTLS), sandbox environments.

## Phase 2 – Platform hardening (3–6 months)
- **High availability**: ≥2 API and worker instances per zone behind a load balancer; Redis in HA mode (Sentinel/managed);
  PostgreSQL HA (synchronous replica + automatic failover, PITR); S3-compatible object storage with replication/versioning.
- **Disaster recovery**: secondary in-Kingdom site; proposed targets RPO ≤ 5 min, RTO ≤ 30 min; tested runbooks; backup encryption & restore drills.
- **Scalability**: horizontal scaling of stateless API; SignalR via Redis backplane (already supported) or managed SignalR; worker
  partitioning (outbox `FOR UPDATE SKIP LOCKED`, per-job locks); read models for dashboards.
- **Edge**: WAF, DDoS protection, TLS 1.2+/HSTS, rate limits per tenant, bot protection on SOS endpoints.
- **Secrets & keys**: vault/KMS/HSM, key rotation, short-lived credentials.

## Phase 3 – Integrations (6–12 months)
- Border control events (secure push + reconciliation), insurer core systems (eligibility, claims/GOP), international assistance
  companies, hospital networks, evacuation providers, messaging (SMS gateway licensed in KSA, WhatsApp Business API, e-mail, FCM/APNs).
- Message broker (if volumes require) replacing the database outbox poller; schema registry; integration monitoring.
- Apple SafetyKit entitlement request (if crash detection is pursued) and Android OEM partnerships; legal review.

## Phase 4 – Operations (continuous)
- 24/7 NOC with on-call rotations, runbooks, incident management (ITIL), service desk for citizens and partners.
- Centralised monitoring: OpenTelemetry → APM, log aggregation (SIEM), SLO dashboards (SOS persistence, acknowledgement, integration latency), synthetic probes.
- Business continuity: manual fallback procedures (phone hotline, embassy channel) when the platform is degraded.
- Governance: periodic access reviews, audit-log retention and tamper-evidence (WORM storage), KPIs for insurers/SLA contracts.

## Functional backlog beyond MVP
Optional extra travel insurance (baggage, trip cancellation) with payments; claims settlement and reconciliation; multi-currency
financial ledger with authoritative FX feeds; hospital network portal; family app access with granular consents; advanced analytics;
Arabic PDF generation with full shaping; accessibility certification; native push via FCM/APNs.
