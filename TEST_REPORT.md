# MA'AKOM – Test Report

Every result below was produced by actually running the suite on 2026-12-03 against this repository (commit history of
that day). Nothing was skipped or disabled to obtain a pass; where something was **not** executed, it is stated.
Machine-readable summary: [docs/evaluation/test-results-summary.json](docs/evaluation/test-results-summary.json).
Raw outputs are regenerated in `test-results/` by `scripts/test.*` (git-ignored).

**Brand switch (session 3).** After the switch was added, these suites were re-run:
- backend unit and integration;
- portal;
- Flutter;
- scenarios and PKCE;
- Playwright: once with `MAAKOM_BRAND=maakum` and once with `MAAKOM_BRAND=classic`.

The persistence and load results below predate that change and were not repeated. The change touches neither of them.

**Public HTTPS deployment (session 4, 2026-12-04).** Re-run after the change: backend unit (80/80) and integration (20/20);
scenarios, PKCE and Playwright against the normal local stack. In addition, the internet-facing mode was rehearsed with
`docker-compose.public.yml` and a self-issued certificate on `https://localhost:8443` (section 4). The server route was then
run for real (Google Cloud VM, Let's Encrypt certificate on an sslip.io name) and tested over the internet (section 4).
The Cloudflare tunnel was **not** executed.

## Environment

| Item | Value |
|---|---|
| Host | Windows 11 Pro, Docker Desktop (Engine 29.7.2), .NET SDK 10.0.302 |
| Stack under test | `docker compose up --build -d` – images `maakom/api`, `maakom/migrator`, `maakom/mock-services`, `maakom/portal`, `maakom/citizen-web` (1.0.0) + PostgreSQL/PostGIS, Redis, MinIO, nginx proxy at `http://localhost:8080` |
| Test containers | `node:24.20.0-bookworm-slim` (portal), `mcr.microsoft.com/playwright:v1.64.0-noble` (browser E2E, Chromium), `python:3.13-alpine` (scenarios, load, persistence), `instrumentisto/flutter:3.41.6-androidsdk36-r0` (Flutter, APK), Testcontainers PostGIS (backend integration) |
| Data | synthetic seed data (55 citizens, 3 insurers, 21 hospitals, 14 embassies, 6 transport providers, 63 cases at seed time) |

## Summary

| Suite | Command | Result |
|---|---|---|
| Backend unit tests (xUnit) | `scripts/test.sh --backend` | ✅ **80 / 80** passed |
| Backend integration tests (real host + PostGIS Testcontainer, fakes for external systems) | `scripts/test.sh --backend` | ✅ **20 / 20** passed |
| Portal unit tests (Angular, vitest) | `scripts/test.sh --portal` | ✅ **50 / 50** passed (10 files; re-run 2026-12-04 after the map fix) |
| Flutter analyze + unit/widget tests + headless integration test | `scripts/test.sh --flutter` | ✅ analyze: no issues · **61 / 61** unit/widget · **1 / 1** integration (`flutter-tester`) |
| Mandatory scenarios S1–S10 against the Docker stack | `scripts/test.sh --scenarios` | ✅ **10 / 10** passed |
| OIDC authorization code + PKCE through the sign-in page | `scripts/test.sh --scenarios` | ✅ **3 / 3**: Maakom_Portal as ops.officer; Maakom_Citizen as citizen.france with the web redirect and with the mobile redirect `sa.maakom.demo://callback`. Each token is accepted by `/api/app/me`. The mobile flow also passed against the LAN address `http://192.168.100.85:8080` |
| Playwright browser tests against the Docker stack | `scripts/test.sh --e2e` | ✅ **20 / 20** passed with `MAAKOM_BRAND=maakum` (1.0 min) and **20 / 20** with `MAAKOM_BRAND=classic` |
| Persistence & recovery (S10b) | `persistence_check.py prepare` → `docker compose restart api worker postgres redis minio` → `verify` | ✅ passed (before the brand change) |
| Load test (20 users × 10 requests) | `tests/load/load_test.py 20 10` | ✅ 0 errors, targets met (before the brand change) |
| Full stack build + health | `docker compose up --build -d`, `scripts/health-check` | ✅ all services healthy |
| Internet-facing mode, rehearsed locally (Caddy HTTPS front, demo password hidden, `https://localhost:8443`) | see section 4 | ✅ scenarios **10 / 10**, PKCE **3 / 3**, Playwright **20 / 20** over HTTPS |
| Public server (Google Cloud VM, Doha; `scripts/deploy-public.sh`; Let's Encrypt), tested from the development PC over the internet | see section 4 | ✅ health checks; PKCE **3 / 3**; scenarios **10 / 10** (S2 passed on a re-run after a DNS failure on the PC side); Playwright **20 / 20** (one test passed on its automatic retry). Tunnel **not executed** |
| Android APK build | `scripts/build-apk.sh` | ✅ rebuilt with the `maakum` brand and inspected (not installed on a device/emulator) |
| iOS build | – | ❌ **not executed** (requires macOS/Xcode; see MOBILE_BUILD_GUIDE) |

## 1. Backend (xUnit)

- **Unit (64)** – `StateMachineTests` (8 tests; every state of the six machines declared, valid/invalid transitions, strict
  evacuation ordering), `DomainRuleTests` (16; acknowledgement, reopen, coordinates, referral, GOP validation, evacuation
  clearance and scheduling, exceptional coverage four-eyes rule, SLA acceleration/warning/breach, coverage window, crash event,
  priority derivation), `SecurityTests` (13; citizen/insurer/embassy scoping, role without scope, medical documents, internal
  attachments, webhook signature + replay window, upload content sniffing, file-name sanitising, identifier masking, template
  rendering, least-privilege permission matrix, honest crash-detection capability), `BrandingTests` (brand resolution
  incl. unknown/empty values, brand-sheet palette and wordmark, PDFs render in either brand). Theories expand to 75 cases.
- **Integration (20)** – real ASP.NET Core host (`WebApplicationFactory`) on a disposable PostGIS container: profile/workspace,
  negative authorisation (citizen ↔ citizen, insurer ↔ insurer, embassy jurisdiction, GOP/exceptional permissions, medical
  documents), SOS persisted with reference/timeline/SLA and idempotent under concurrency, embassy alert for critical cases,
  SOS without coverage, citizen cancellation rules, internal notes never reach the citizen, outbox exactly-once with idempotency
  key and external reference, retries → dead letter → escalation, webhook signature + duplicate suppression, return to the
  Kingdom ends coverage but keeps active cases, SLA breach → escalation → supervisor notification, real-time SOS to operations
  but not to other citizens, anonymous `GET /api/app/branding` + landing page rendered in the configured brand with its
  favicon.

## 2. Mandatory evaluation scenarios (API, against the Docker stack)

| # | Scenario | Result | Evidence returned |
|---|---|---|---|
| S1 | Automatic insurance activation (border departure → coverage → notification; duplicate ignored) | ✅ | certificate MKC-2026-0100048 |
| S2 | Emergency SOS in France – full lifecycle to closure (coverage, referral, hospital via signed webhook, GOP + PDF, treatment, resolve, close, citizen timeline) | ✅ | MAK-2026-001291 |
| S3 | Medical evacuation: fit-to-fly, financial approval, provider, KSA receiving hospital, multi-segment transport, milestones | ✅ | MAK-2026-001292 |
| S4 | Unconscious citizen registered by embassy (out-of-jurisdiction refused), identified, processed, embassy follows | ✅ | MAK-2026-001293 |
| S5 | Exceptional coverage: ineligible → request → approver decision → audit trail | ✅ | EXC-2026-0016 |
| S6 | SLA breach: unacknowledged critical case → escalation → supervisor notified → governance counters | ✅ | MAK-2026-001295 |
| S7 | Offline SOS & recovery: idempotent retries create exactly one case | ✅ | MAK-2026-001296 |
| S8 | Simulated accident detection: confirm creates a case, cancel creates none | ✅ | MAK-2026-001297 |
| S9 | Security & data isolation (negative authorisation, document protection, upload validation) | ✅ | all negative checks enforced |
| S10 | Integration reliability: outbox delivery, idempotent webhooks, deduplicated events | ✅ | 1002 simulated deliveries recorded |

The browser-level halves of S1, S2 and S7 are additionally covered by Playwright (section 3).

## 3. Browser end-to-end (Playwright 1.64, Chromium, against `http://localhost:8080`)

| Spec | Test | Result |
|---|---|---|
| landing | landing page states demonstration status, links all apps, shows demo password | ✅ |
| landing | `/health/live` and `/health/ready` report healthy | ✅ |
| landing | anonymous API call → 401 without stack trace | ✅ |
| landing | OIDC discovery advertises the public origin behind the proxy; S256 supported | ✅ |
| landing | Swagger UI served | ✅ |
| brand | landing and sign-in pages carry the API's brand (`data-brand`, logo, name, title, favicon served, `--primary` token) | ✅ maakum · ✅ classic |
| brand | portal applies the brand before rendering (`--mk-primary`, sidebar logo/name, `· <brand>` tab titles, favicon) | ✅ maakum · ✅ classic |
| brand | citizen app reads the brand at start-up, names itself accordingly, remembers it and paints it before Flutter starts on reload | ✅ maakum · ✅ classic |
| signin-help | demo help shows the shared password; picking a staff account fills the form and signs in | ✅ |
| signin-help | simulated Nafath: picking a demo citizen fills the national ID; the number step explains the simulated approval; no confusing "I approved" step | ✅ |
| portal | unknown account refused on the sign-in page | ✅ |
| portal | operations officer → operations dashboard, live KPIs, no admin/insurer navigation | ✅ |
| portal | insurer → own workspace; a case not referred to it shows "Case not found" | ✅ |
| portal | governance → KPIs, SLA compliance, PDF summary download | ✅ |
| portal | CSV reports from persisted records; audit export 403 for governance, allowed for auditor, hidden in the UI | ✅ |
| portal | Arabic switch → `dir="rtl"`, `lang="ar"` and back | ✅ |
| operations-realtime | SOS submitted by a citizen appears in the live inbox **without reload**; acknowledge and assign in the case workspace; server state and citizen timeline verified | ✅ |
| simulator | border departure sent from the simulator UI → *Processed* → new certificate active on the citizen's card | ✅ |
| citizen-web | first run (language → onboarding → privacy), simulated Nafath sign-in, *Active* insurance card, SOS confirmed by the server ("Received by <brand name>" + reference); operations sees the case with browser GPS and country | ✅ |
| citizen-web | offline SOS: kept on the device ("NOT yet received"), no case on the server; back online → sent automatically → exactly one new case | ✅ |

## 4. Persistence, performance and deployment

- **Persistence (S10b)**: case MAK-2026-001502 with 7 timeline entries, messages and a document survived a restart of api,
  worker, postgres, redis and minio; a credential issued before the restart still worked; outbox work pending at restart was
  delivered afterwards; a re-delivered integration event was ignored.
- **Load** (20 concurrent users × 10 requests each, 2.3 s total): 0 errors. SOS submission p50 139 ms / p95 168 ms / max
  185 ms (target p95 < 1000 ms; SLA persistence < 5 s). Operations inbox p50 86 ms / p95 114 ms / max 125 ms (target
  p95 < 1500 ms). Single host, demo data volume – not a capacity statement.
- **Deployment**: all images built from source; all services report healthy (`docker compose ps`, `scripts/health-check`).
- **Internet-facing mode (rehearsal)**: `docker-compose.public.yml` (Caddy front, nginx on 127.0.0.1 only) with
  `MAAKOM_PUBLIC_URL=https://localhost:8443`, `MAAKOM_FORWARD_LIMIT=2`, `MAAKOM_SHOW_DEMO_PASSWORD` off, and Caddy's
  self-issued certificate. Ports 80/443 were taken on the test machine, so the front listened on 8443. Results:
  - discovery publishes `https://` endpoints and the matching issuer; HSTS is sent;
  - the landing and sign-in pages do not contain the demo password;
  - PKCE sign-in passes for the portal, citizen web and mobile clients (3/3);
  - scenarios pass 10/10; Playwright passes 20/20 (`MAAKOM_E2E_IGNORE_HTTPS_ERRORS=1` for the self-issued certificate), including live SignalR updates over `wss`;
  - the API's audit log recorded the visitors' addresses, not those of Caddy or nginx.

  Afterwards the stack was returned to local mode and the scenarios, PKCE and Playwright passed again (10/10, 3/3, 20/20).
- **Public server (real deployment, 2026-12-04)**: a Google Cloud VM (e2-standard-2, Ubuntu 24.04, `me-central1`) deployed
  with `scripts/deploy-public.sh <ip>.sslip.io`. Results:
  - the certificate is from Let's Encrypt and verifies; HTTP redirects to HTTPS (308); HSTS is sent; port 8080 is not reachable from the internet;
  - the server's health check passed; discovery publishes `https://` endpoints with the public issuer; the landing page does not contain the demo password;
  - from the development PC over the internet: PKCE 3/3; scenarios 10/10, with S2 first failing on a temporary DNS lookup error on the PC (the internet connection had just come back) and passing when re-run;
  - Playwright 20/20: 19 passed at once, and the offline-SOS test failed its first attempt while the citizen app was still loading over the slow link, then passed on its automatic retry;
  - the APK built for the public address (built-in address checked, signature verified) is served at `/downloads/`, and the downloaded file's checksum matches the build;
  - after testing, the demo data was reset to the seed (55 citizens, 63 cases) and sign-in was re-checked.

## 5. Flutter (citizen app)

- `flutter analyze --no-fatal-infos`: **No issues found**.
- `flutter test` (**61 / 61**): `brand_test` (brand parsing, `const` brand colours resolve against the active palette,
  every brand defines every colour role, product name in strings, brand loader: API → remembered → default and no start-up
  delay when the API is slow, logo per brand), `api_client_test` (ABP/OAuth error parsing, transient classification, bearer and
  Accept-Language headers, 401 → refresh → retry, multipart media upload), `pkce_auth_test` (PKCE S256, state survives the
  redirect, endpoints rebased on the configured origin, refresh rotation, expiry handling), `router_flow_test` (first run through
  the real router guards), `sos_queue_test` (persist-before-send, backoff, same client request id on every retry, restart
  recovery, server rejection), `widgets_test` (SOS confirmation step, offline indicator states incl. Arabic, insurance card
  states and flip, RTL/LTR rendering, accessible SOS button).
- `integration_test/sos_queue_flow_test.dart` on the headless `flutter-tester` device (**1 / 1**): SOS outbox through the real
  HTTP client stack against a fake operations centre (offline → timeout → app restart → online, server-side deduplication).
- Against the real stack the web build is covered by Playwright (section 3).

## 6. Android APK

`scripts/build-apk.sh` (Flutter 3.41.6 container, default API `http://10.0.2.2:8080`, brand `maakum` from `.env`) produced
`release/android/maakom-citizen-demo.apk`, rebuilt after the brand change: 60.4 MB, SHA-256
`180d114286e6c5c1170817845181d451edb4378a947b1262612d3b6c595523a9`. Gradle `assembleRelease` took 307 s for this build.

The first build of the day took ≈41 minutes. That build downloaded the Android NDK (≈1.2 GB) inside the throwaway container.

Inspection with the SDK tools (`aapt2 dump badging`, `apksigner verify`):

| Property | Value |
|---|---|
| Package / version | `sa.maakom.demo.citizen` · versionName 1.0.0 · versionCode 1 |
| SDK | minSdk 24 (Android 7.0) · targetSdk 36 · compileSdk 36 |
| Label | معكم MA'AKOM (the launcher label is not brand-dependent) |
| Launcher icon | `maakum` set: white arc and Beacon dot on a Midnight tile. Extracted from the APK (`res/o-.png`, 640 dpi) and inspected |
| Permissions | INTERNET, ACCESS_NETWORK_STATE, ACCESS_COARSE_LOCATION, ACCESS_FINE_LOCATION, RECORD_AUDIO (+ AndroidX internal receiver permission) |
| ABIs | arm64-v8a, armeabi-v7a, x86_64 |
| Signature | **verifies** (APK Signature Scheme v2) – Android **debug** certificate (`CN=Android Debug`): demonstration only, not for distribution |

**Phone build.** The emulator build above cannot sign in on a phone, because `10.0.2.2` exists only in the emulator. It is
replaced in `release/android/` by `scripts/build-apk.sh http://192.168.100.85:8080`: 60.4 MB, SHA-256
`2da098049f2e5781e0e2fc6c4baed5a8ea96f9fbf2a5d847c3fd6dae7a16b0ed`.

Inspection of the phone build:
- `http://192.168.100.85:8080` is compiled into `libapp.so`.
- The compiled network security config allows plain HTTP to `192.168.100.85` in addition to the emulator/localhost hosts.
- The signature verifies.
- The checked-in config is restored after the build.

**Not executed:** sign-in on the phone itself. The server side of that flow was exercised over the LAN address by
`pkce_flow_check.py citizen.france --mobile`.
The same Dart code paths (PKCE, SOS queue, API client) are covered by the Flutter tests above, and the identical app logic
runs in the browser tests through the web build.

## 7. Defects found during this verification and fixed

| Defect | Found by | Fix | Regression test |
|---|---|---|---|
| OIDC discovery advertised `http://maakom_api/...` behind the proxy → portal sign-in failed ("https for all urls required") | Playwright exploration | nginx forwards `Host`/`X-Forwarded-*` in every location | Playwright discovery test |
| Portal blank after sign-in (NG0203: `inject()` after `await` in `authGuard`) | Playwright exploration | services resolved before the first `await` | `guards.spec.ts` (fails on the old code) |
| Reports page offered the audit CSV to non-auditors (API 403) | Playwright | permission-driven export list | `reports.spec.ts` + Playwright |
| `docker run -w` broken under Git Bash (MSYS path conversion) | APK build script | `scripts/common.sh` disables conversion for `docker` only (a first, global version broke `curl -o /dev/null` in the health check – caught and scoped) and uses a Windows-form repo path | health check, `--portal`, `--e2e` and APK runs through the scripts |
| Portal container had no health probe | `docker compose ps` review | `/healthz` + `HEALTHCHECK` | container reports healthy |
| The default APK (`http://10.0.2.2:8080`) could not sign in on a physical phone. The build script left the Android HTTP exception to a manual edit. Its first automation kept a backup file inside `res/xml`, which Gradle rejects (*file name must end with .xml*) | user report; APK build | `build-apk` takes the LAN URL and allows plain HTTP to that host for that build only (`tool/allow_cleartext_host.sh`, backup outside `res/`); guide rewritten | `pkce_flow_check.py --mobile` in `scripts/test --scenarios`; APK inspected |
| Sign-in help said "press the green button" (the button is blue in the MA'AKUM brand); map legend said "green = other" | screenshots under both brands | colour-neutral wording; legend names the brand's colour | brand screenshots |
| Behind an HTTPS front, sign-in would have published `http://` endpoints: nginx replaced the front's `X-Forwarded-Proto: https` with its own scheme | discovery check through the proxy with a forwarded `https` | nginx passes the front's scheme on (`$maakom_forwarded_proto`) | HTTPS rehearsal: discovery check + Playwright discovery test over HTTPS |
| After a change of `MAAKOM_PUBLIC_URL` (or `MAAKOM_EXTRA_ORIGINS`), sign-in failed with "redirect_uri is not valid": the migrator updated the database, but the API kept serving client registrations cached in Redis | HTTPS rehearsal (PKCE check) | the API drops cached OpenID Connect client registrations at start-up (it starts after the migrator) | PKCE 3/3 after switching to HTTPS and back to local |
| The portal map never displayed: the production build exposes Leaflet's API only on `default`, so `L.map` was undefined and the map always showed "Map tiles are unavailable (offline)" | preparing the presentation video (screenshot review) | `leafletApi()` unwraps the module | `map.component.spec.ts` (3 tests); map rendered with OpenStreetMap tiles in the recording |
| A new machine could not start the stack: `worker` reuses the `maakom/api` image but had no build section, so Compose tried to pull it from Docker Hub | first real server deployment | `worker` has the same build section as `api` | server deployment |
| A new machine could not pull the object-storage image: MinIO no longer publishes public images (`quay.io` 401, Docker Hub denied) | first real server deployment | image copied from the development PC (`docker save` / `docker load`); `MAAKOM_MINIO_IMAGE` override; the deploy script stops with instructions if the image is missing; KNOWN_LIMITATIONS B.20 | server deployment |
| Sign-in page did not tell users which national IDs exist, told them to "open the Nafath app" (none exists in the demo) next to an "I approved – continue" button that fails without approval, and did not show the demo password (the citizen app said it did) | user report | demo-mode help box: shared password + clickable citizen IDs and staff accounts; clear simulated-approval wording; real-flow button hidden in demo mode | `signin-help.spec.ts` |

## 8. Not executed / limits of this evidence

- iOS build and any test on a physical device or Android emulator (no macOS; no emulator in the environment).
- Public deployment: the Cloudflare tunnel (`scripts/share-tunnel.*`) was not executed. The public server was tested from the
  development PC only, not from the evaluators' networks or phones; the APK was not installed on a device.
- Flutter `integration_test` on a device (only the headless `flutter-tester` run).
- Screens without automated UI tests are listed in [KNOWN_LIMITATIONS.md](docs/evaluation/KNOWN_LIMITATIONS.md) (B.16) and in the
  [traceability matrix](docs/product/TRACEABILITY_MATRIX.md).
- No penetration test, WCAG audit, licence scan or multi-host/HA test was performed.
