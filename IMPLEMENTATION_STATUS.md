# IMPLEMENTATION_STATUS – authoritative progress record

_Last updated: 2026-12-03 (session 2)._ Legend: ✅ implemented & verified by executed tests · 🟡 implemented, partially
verified · ⏳ in progress · ❌ not done. Requirement-level detail: [docs/product/TRACEABILITY_MATRIX.md](docs/product/TRACEABILITY_MATRIX.md).
Executed evidence: [TEST_REPORT.md](TEST_REPORT.md).

## Increments

| Increment | Status | Evidence |
|---|---|---|
| 0 Discovery & foundation | ✅ | Docker 29.7, .NET SDK 10.0.302; Node/Flutter tool chains run in pinned containers. Repo structure, ADRs, architecture docs. |
| 1 Core platform | ✅ | ABP modules, OpenIddict, organisations/jurisdictions, citizens, reference data, seed data, audit, integration abstractions. |
| 2 Citizen app & SOS | ✅ | Backend SOS (idempotent, SLA, real time); Flutter app (Android/iOS/Web) with offline-first SOS queue. Web build exercised by Playwright (Nafath sign-in, SOS, offline SOS). |
| 3 Operations centre | ✅ | Backend + Angular operations workspace (dashboard, live inbox, case workspace, actions). Playwright: live inbox + acknowledge/assign. |
| 4 Partner portals | ✅ / 🟡 | Insurer/assistance, hospital coordination, GOP + demo PDF, embassy – backend verified by S2/S4/I tests; portal insurer isolation by Playwright; other partner screens by exploratory runs only. |
| 5 Evacuation, governance | ✅ / 🟡 | Backend verified (S3, S5, S6, unit/integration); governance dashboard + reports by Playwright; evacuation board UI by exploratory run only. |
| 6 Integration simulator | ✅ | Backend + mock-services + portal simulator; Playwright border-event flow. |
| 7 Evaluation release | ✅ | `docker compose up --build -d`, health check, all suites executed (TEST_REPORT), docs set complete. Android APK built and inspected. iOS not built. |

## Verification (executed in this delivery – details in TEST_REPORT.md)

| Check | Result |
|---|---|
| Backend unit tests | ✅ 64/64 |
| Backend integration tests (real host + PostGIS Testcontainer) | ✅ 19/19 |
| Portal unit tests (vitest) | ✅ 38/38 |
| Flutter analyze + unit/widget + headless integration | ✅ no issues; 53/53; 1/1 |
| API scenarios S1–S10 vs Docker stack | ✅ 10/10 |
| OIDC code + PKCE via sign-in page (portal + citizen clients) | ✅ 2/2 |
| Playwright browser tests vs Docker stack | ✅ 17/17 |
| Persistence across container restarts | ✅ |
| Load test 20 users × 10 requests | ✅ 0 errors; SOS p95 168 ms; inbox p95 114 ms |
| Android APK build | ✅ `release/android/maakom-citizen-demo.apk` (60.4 MB, debug-signed, verified with aapt2/apksigner; not installed on a device) |

## Defects found and fixed in session 2
1. Reverse proxy did not forward `Host`/`X-Forwarded-*` in locations that set their own headers → OIDC discovery advertised
   `http://maakom_api/...` → portal sign-in failed. Fixed in `infrastructure/reverse-proxy/nginx.conf`; Playwright discovery test.
2. Portal `authGuard` called `inject()` after `await` (NG0203) → blank portal after sign-in. Fixed; regression unit test.
3. Portal reports page offered the audit-trail CSV to non-auditors (API answered 403). Export list now permission-driven; unit +
   Playwright tests.
4. Shell scripts under Git Bash: MSYS path conversion broke `docker run -w`. Fixed in `scripts/common.sh` (scoped to `docker`).
5. Portal image had no health probe (only service without health status). `/healthz` + `HEALTHCHECK` added.
6. Sign-in page usability (user report): no hint of demo national IDs/password and a misleading "open the Nafath app" step.
   Demo-mode help box with the shared password and clickable accounts; simulated-approval wording; Playwright tests.
7. Hygiene: an ad-hoc script embedded a local development password; the persistence-check state file (short-lived test
   credential) was tracked. Both removed from the working tree and ignored; they remain in local git history (nothing pushed).

## Continuation state / next steps
- Production-readiness work is listed in [docs/evaluation/PRODUCTION_ROADMAP.md](docs/evaluation/PRODUCTION_ROADMAP.md);
  open gaps in [docs/evaluation/KNOWN_LIMITATIONS.md](docs/evaluation/KNOWN_LIMITATIONS.md).
- Broaden automated UI coverage (embassy/evacuation/admin portal workspaces, chat voice notes, evacuation tracking, crash
  countdown) – currently covered at API level only.
- Before publishing the repository: consider squashing local history (see item 7 above).

## Assumptions & open business decisions (not defects)
- Coverage is activated automatically on a recorded departure for every registered beneficiary (configurable); policy terms, limits,
  exclusions, SLA targets and the funding model of exceptional coverage are illustrative and require authorisation.
- Default insurer allocation = weighted pool (40/35/25 fictional insurers); single-insurer and round-robin are configurable.
- Non-critical acknowledgement SLA (300 s) is an additional demonstration target beyond the brief's list.
- Crash-confirmation timeout auto-creates a critical case (configurable) – mirrors common device behaviour; confirm/cancel per brief.
- Reopen window for closed cases: 30 days (configurable `Maakom:ReopenWindowDays`).
