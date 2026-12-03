# Software Requirements Specification – MA'AKOM

Requirement IDs are referenced by the [traceability matrix](TRACEABILITY_MATRIX.md). "Shall" statements derive from the
evaluation brief; implementation status and evidence are tracked in the matrix and in `IMPLEMENTATION_STATUS.md`.

## Functional requirements

### Identity & access (IAM)
- **IAM-01** The system shall authenticate users with OpenID Connect (authorization code + PKCE for public clients).
- **IAM-02** The system shall provide an identity-provider abstraction for national identity (Nafath) with a demonstration flow.
- **IAM-03** The system shall implement the 13 roles and a least-privilege permission matrix enforced on the backend.
- **IAM-04** The system shall enforce resource-level authorisation (citizen ownership, insurer, assistance provider, embassy jurisdiction).
- **IAM-05** The system shall provide working demonstration accounts for each major role.

### Citizen application (CIT)
- **CIT-01** Onboarding, language selection (Arabic default), privacy and permission explanations, login/logout, secure token handling.
- **CIT-02** Profile, dependents with explicit follow permission, emergency contacts.
- **CIT-03** Home with name, destination, insurance status (Active/Inactive/Pending), digital card, prominent SOS, active case, contacts, hospitals, benefits, embassy info, notifications, my cases.
- **CIT-04** SOS: client request id, GPS (with permission) or manual location, optional details/media; persisted server-side; reference returned only after persistence; idempotent; offline queue with pending/failed indicators and recovery after restart; cancellation of accidental requests; local emergency guidance; never auto-dial in demo.
- **CIT-05** Active case: status, priority, officer, insurer, hospital, coverage, GOP, evacuation, last update, timeline, chat, documents, contacts; real-time updates; survives restart.
- **CIT-06** Communication: text, voice, images, documents, timestamps, delivery/read status, persistent history.
- **CIT-07** Evacuation tracking incl. segments, clearance, provider, destination, ETA; visible to authorised family.
- **CIT-08** Nearby hospitals (geospatial), embassy directory, travel registration, location preferences (grant/revoke), notifications inbox, awareness/FAQ, emergency numbers, future-feature screen (no payments).
- **CIT-09** Crash detection: consent, capability model, confirmation/cancellation of simulated events.

### Operations centre (OPS)
- **OPS-01** Dashboard with database-derived KPIs, charts, filters, drill-down, date ranges, geographic view.
- **OPS-02** Live inbox: real-time arrival, indicators, filters (priority, country), search, assignment/reassignment, escalation, duplicate detection, manual creation.
- **OPS-03** Case workspace with all case data, internal vs citizen-visible notes, timeline, SLA timers, escalation and audit history.
- **OPS-04** Actions: acknowledge, assign, contact, update, request documents, verify coverage, refer, coordinate hospital, request GOP, initiate evacuation, escalate, notify embassy, resolve, close, reopen with audited reason.

### Insurance & assistance (INS)
- **INS-01** Insurers access only cases referred to them; dashboard; acknowledge/accept/reject with reason/request information.
- **INS-02** Assign assistance provider; hospital selection and acceptance; treatment status; evacuation registration/providers; operational updates; external references; SLA monitoring.
- **INS-03** GOP records (reference, case, insurer, hospital, amount, currency, dates, services, status, documents) and downloadable demo PDF marked "DEMO – NOT A VALID FINANCIAL GUARANTEE".
- **INS-04** Configurable insurer allocation: single insurer, multiple insurers, insurance pool.

### Embassy (EMB)
- **EMB-01** Jurisdiction-scoped dashboard and cases; create cases on behalf of citizens incl. unconscious/unidentified; follow updates; notifications; messaging with operations; consular assistance records.
- **EMB-02** No unrestricted medical documents, no insurance approvals or GOPs; manual cases enter the same workflow.

### Medical evacuation (EVA)
- **EVA-01** 14-step workflow with clinician-recorded fit-to-fly, financial approval, provider, receiving hospital, planning, segments, pickup, transit, arrival, handover, completion; multi-country segments; independent status; no automated clinical decisions.

### Governance (GOV)
- **GOV-01** Executive dashboard: statistics by country/insurer/category, evacuation stats, financial exposure by currency, response times, SLA compliance, insurer performance, hospital response, exceptional requests, audit, trends; filters.
- **GOV-02** CSV and PDF reports; no currency mixing without explicitly configured and recorded exchange rates.
- **GOV-03** Exceptional coverage workflow with reason, documents, reviewer decision, financial authorisation and case continuation; never automatic.

### Coverage & travel (COV)
- **COV-01** Border-crossing events: validation, deduplication, travel record, configurable activation rules, coverage activation, event publication, citizen notification, card update.
- **COV-02** Configurable termination on return; duplicate, delayed, missing-insurance, multiple-trip and return-with-active-case scenarios; ongoing cases never abandoned.

### Workflow & platform (WF / INT / SLA / NOT / DOC / AUD)
- **WF-01** Separate state machines (case, coverage, referral, GOP, treatment, evacuation) validated on the backend with transition history (actor, timestamp, reason, correlation id).
- **INT-01** Provider-independent integration interfaces with functional mock adapters supporting success, rejection, delay, temporary/permanent failure, retries, idempotency, external references, signed webhooks.
- **INT-02** Integration simulator UI triggering real downstream behaviour.
- **INT-03** Transactional outbox/inbox and integration event deduplication.
- **SLA-01** Configurable persistent SLA engine with warning, breach, automatic escalation, supervisor/insurer notification, recurring obligations, reports, restart-safe processing, accelerated demo mode.
- **NOT-01** Notification centre: in-app, real-time, push/SMS/WhatsApp/email adapters, bilingual templates, required triggers, local delivery inbox, no real external sends by default.
- **DOC-01** Documents & attachments with validated uploads, size limits, protected download.
- **AUD-01** Audit logging of business actions with sensitive-data redaction.
- **DEMO-01** ≥50 citizens, family members, ≥3 insurers, assistance providers, ≥15 hospitals, ≥10 embassies, ≥5 evacuation providers, ≥50 cases across statuses (8 scenario countries), evacuations, GOPs, notifications, SLA breaches, exceptional cases; demo-only reset.

## Non-functional requirements (NFR)
- **NFR-01** Reliable SOS persistence (≤ 5 s); **NFR-02** real-time updates; **NFR-03** persistence across restarts;
- **NFR-04** security & data isolation; **NFR-05** responsive bilingual RTL/LTR UIs, accessibility;
- **NFR-06** observability (structured logs, correlation ids, OpenTelemetry, health checks);
- **NFR-07** graceful degradation on external failures; **NFR-08** local Docker Compose deployment with scripts;
- **NFR-09** pinned open-source dependencies only; **NFR-10** automated tests incl. negative authorisation tests;
- **NFR-11** measured performance (basic load test).
