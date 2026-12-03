# IMPLEMENTATION_STATUS – authoritative progress record

_Last updated: 2026-12-03 (session 1)._ Legend: ✅ implemented & verified · 🟡 implemented, partially verified · ⏳ in progress · ❌ not done.

## Increments

| Increment | Status | Evidence |
|---|---|---|
| 0 Discovery & foundation | ✅ | Environment: Docker 29.7, .NET SDK 10.0.302, Node 24, no local Flutter (Docker image used). Repo structure, ADRs, architecture docs. |
| 1 Core platform | ✅ | ABP modules, OpenIddict, organisations/jurisdictions, citizens, reference data, seed data, audit, integration abstractions. Unit + integration tests pass. |
| 2 Citizen app & SOS (backend) | ✅ | SOS idempotency (lock + unique index), timeline, SLA clocks, SignalR. Scenario S2/S7 pass. |
| 2 Citizen app (Flutter) | ⏳ | Being built in `mobile/maakom_flutter` (see section "Frontends"). |
| 3 Operations centre (backend) | ✅ | Inbox/list filters, case workspace DTO with allowedActions, assignment, messaging, documents, referral. |
| 4 Partner portals (backend) | ✅ | Insurer/assistance actions, hospital coordination, GOP + demo PDF, embassy cases & consular records. |
| 5 Evacuation, governance (backend) | ✅ | 14-milestone evacuation, exceptional coverage, SLA engine + escalation, dashboards, CSV/PDF reports. |
| 6 Integration simulator (backend + mock-services) | ✅ | Border events, insurer/hospital/evacuation webhooks, behaviours, delivery inbox, crash events, SLA acceleration, demo reset. |
| 3–6 Angular portal | ⏳ | Being built in `web/maakom_portal`. |
| 7 Evaluation release | ⏳ | Docker backend verified; full stack pending frontends; docs in progress. |

## Verification so far (actually executed)

| Check | Result |
|---|---|
| `dotnet build backend/Maakom.slnx` | ✅ success |
| Unit tests (`backend/test/Maakom.UnitTests`) | ✅ 64/64 |
| Integration tests (`backend/test/Maakom.IntegrationTests`, real host + PostGIS Testcontainer) | ✅ 18/18 |
| API scenarios S1–S10 vs local API | ✅ 10/10 |
| API scenarios S1–S10 vs Docker backend (api + worker + mock-services + Redis + MinIO) | ✅ 10/10 |
| OIDC code+PKCE via login page (portal + citizen clients) | ✅ |
| Persistence across container restarts (S10b) | ✅ case/messages/doc/timeline kept, pre-restart token valid, pending outbox drained, duplicate event ignored |
| Load test 20 users × 10 req (Docker) | ✅ 0 errors; SOS p95 780 ms; inbox p95 369 ms |
| Docker images: api, migrator, mock-services | ✅ built |
| Docker images: portal, citizen-web | ⏳ pending frontends |

## Frontends (in progress)
- Angular portal: workspaces operations, insurance/assistance, embassy, evacuation, governance, administration, simulator.
- Flutter app: onboarding, OIDC login (web PKCE + flutter_appauth), home + insurance card + SOS (offline queue), active case,
  timeline, chat (text/voice/images/docs), evacuation tracking, hospitals, embassies, profile/family/contacts/consents,
  notifications, content/FAQ, crash confirmation, future-feature screen.

## Continuation state / next steps
1. Integrate frontend results; build `portal` and `citizen` images; `docker compose up --build -d`; `scripts/health-check`.
2. Run Playwright E2E + Flutter tests in containers; fix defects.
3. Build APK (`scripts/build-apk`); finish docs (README, EVALUATION_GUIDE, TEST_REPORT, KNOWN_LIMITATIONS, roadmap, PRD/SRS, traceability).
4. Final delivery report with readiness decision.

## Assumptions & open business decisions (not defects)
- Coverage is activated automatically on a recorded departure for every registered beneficiary (configurable); policy terms, limits,
  exclusions, SLA targets and the funding model of exceptional coverage are illustrative and require authorisation.
- Default insurer allocation = weighted pool (40/35/25 fictional insurers); single-insurer and round-robin are configurable.
- Non-critical acknowledgement SLA (300 s) is an additional demonstration target beyond the brief's list.
- Crash-confirmation timeout auto-creates a critical case (configurable) – mirrors common device behaviour; confirm/cancel per brief.
- Reopen window for closed cases: 30 days (configurable `Maakom:ReopenWindowDays`).
