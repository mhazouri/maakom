# IMPLEMENTATION_STATUS – authoritative progress record

_Last updated: 2026-12-03 (session 3)._ Legend: ✅ implemented & verified by executed tests · 🟡 implemented, partially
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
| 8 Configurable brand | ✅ | MAAKOM_BRAND = `maakum` (new MA'AKUM identity, default) or `classic`. The API serves it at `GET /api/app/branding`; server pages, PDFs, portal and citizen app follow it. Per-brand launcher/PWA icons are chosen at build time. See [BRANDING.md](docs/product/BRANDING.md) and [ADR-0011](docs/architecture/adr/ADR-0011-runtime-brand-switch.md). Playwright passes under both brands. |
| 7 Evaluation release | ✅ | `docker compose up --build -d`, health check, all suites executed (TEST_REPORT), docs set complete. Android APK built and inspected. iOS not built. |

## Verification (executed in this delivery – details in TEST_REPORT.md)

| Check | Result |
|---|---|
| Backend unit tests | ✅ 75/75 |
| Backend integration tests (real host + PostGIS Testcontainer) | ✅ 20/20 |
| Portal unit tests (vitest) | ✅ 47/47 |
| Flutter analyze + unit/widget + headless integration | ✅ no issues; 61/61; 1/1 |
| API scenarios S1–S10 vs Docker stack | ✅ 10/10 |
| OIDC code + PKCE via sign-in page (portal + citizen clients) | ✅ 2/2 |
| Playwright browser tests vs Docker stack | ✅ 20/20 (brand maakum) · 20/20 (brand classic) |
| Persistence across container restarts | ✅ |
| Load test 20 users × 10 requests | ✅ 0 errors; SOS p95 168 ms; inbox p95 114 ms |
| Android APK build | ✅ `release/android/maakom-citizen-demo.apk` (rebuilt with the `maakum` brand, 60.4 MB, debug-signed, verified with aapt2/apksigner; launcher icon inspected; not installed on a device) |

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
   credential) was tracked. Both removed from the working tree and ignored; they remain in git history, which has since been
   pushed to the GitHub remote (origin/main contains those commits).

## Session 3 – brand
- **New MA'AKUM brand applied, with a switch back to `classic`.**
  - Palette: Midnight, Horizon, Beacon (SOS only), Sand, Mist.
  - Logo: the arc-and-dot mark, as SVG; PNG icons are rendered from the same geometry (`branding/render_icons.py`).
  - Name: "MA'AKUM", taken from the logo wordmark. The Arabic name معكم is unchanged.
- **Accessibility steps** where brand colours carry small text are listed in BRANDING.md.
- **Defects found by reviewing the screenshots:**
  - The sign-in help said "press the green button".
  - The map legend said "green = other".

  Both are now brand-neutral or brand-aware.
- **Not changed:**
  - Seeded database texts keep the "MA'AKOM" spelling (KNOWN_LIMITATIONS B.18).
  - The code and project name stay MA'AKOM.

## Session 4 – public deployment for evaluators
- **Internet-facing mode, two routes** ([docs/evaluation/PUBLIC_DEPLOYMENT.md](docs/evaluation/PUBLIC_DEPLOYMENT.md)):
  - **Server:** `docker-compose.public.yml` + `infrastructure/edge/Caddyfile`. Caddy terminates TLS with an automatic certificate and nginx is bound to 127.0.0.1. `scripts/deploy-public.sh <domain|auto>` sets `.env` (including `COMPOSE_FILE`), builds, starts and checks.
  - **This computer:** `docker-compose.tunnel.yml` (Cloudflare quick tunnel). `scripts/share-tunnel.(sh|ps1)` starts it, writes `.env.tunnel` (git-ignored) and re-points the platform; `--stop` / `-Stop` returns to local.
- **New settings:**
  - `MAAKOM_SHOW_DEMO_PASSWORD` (`Maakom:ShowDemoPassword`): hides the shared password on the landing and sign-in pages while demo mode stays on.
  - `MAAKOM_FORWARD_LIMIT` (`ForwardedHeaders:ForwardLimit`): proxies in front of the API, so that the sign-in rate limit sees each visitor's address.
- **Defects found by the HTTPS rehearsal and fixed:**
  - nginx overwrote the front's `X-Forwarded-Proto: https`, so discovery would have published `http://` endpoints.
  - After a change of `MAAKOM_PUBLIC_URL` or `MAAKOM_EXTRA_ORIGINS`, sign-in failed with "redirect_uri is not valid". The migrator updated the DB, but the API served client registrations cached in Redis; the API now drops that cache at start-up. This also affected the LAN setting.
- **Verified:** local HTTPS rehearsal (TEST_REPORT section 4) and local mode unchanged.
- **Deployed:** a Google Cloud VM in `me-central1` (Doha) runs the public demonstration on an `sslip.io` name with a Let's Encrypt
  certificate. The Dammam region (`me-central2`) refused the project. The VM was tested over the internet (TEST_REPORT section 4),
  the APK is served at `/downloads/`, and the demo data was reset afterwards.
- **Fresh-machine defects found by that deployment:** `worker` had no build section, so Compose tried to pull `maakom/api`; the
  MinIO image can no longer be pulled (KNOWN_LIMITATIONS B.20). The first is fixed; the second is worked around by copying the image.
- **Not executed:** the Cloudflare tunnel.

## Session 5 – presentation video
- **Product demonstration video** ([tools/demo-video/README.md](tools/demo-video/README.md), `scripts/make-demo-video.*`):
  - **Content:** a scripted citizen (phone) and operations officer (portal) use the real stack side by side, with bilingual captions (19 steps, title and closing cards). It runs from Nafath sign-in, through SOS and the live alert, to acknowledgement, assignment and chat. Partners follow (insurer, hospital, guarantee of payment), then the timeline and closure, the five other workspaces, an offline SOS and the Arabic switch.
  - **Output:** `release/video/maakum-product-demo.mp4` (1920×1080, about 3.5 min, no audio) plus 6 chapter clips.
  - **Capture:** every repaint through the DevTools screencast. Captions are rendered by Chromium in IBM Plex, and the brand name and colours come from `GET /api/app/branding`.
- **Short Arabic version** (`scripts/make-demo-video.* -Variant ar` / `--ar`):
  - **Content:** both apps in Arabic, Arabic-only captions, mirrored layout. It covers the essential actions only: Nafath, SOS and live alert, opening the case, acknowledge and assign, chat, the partners' steps with the guarantee of payment, closure, the executive dashboard and an offline SOS.
  - **Length:** `release/video/maakum-product-demo-ar-90s.mp4`, about 84 s. Shot time budgets and a 90 s cap are enforced by the composer.
- **Arabic screenshots for presentations** (`scripts/make-screenshots.*`, [tools/screenshots/README.md](tools/screenshots/README.md)): 24 citizen-app screens (1170×2532) and 23 portal screens (2880×1800) in Arabic, from one realistic case driven through its whole life. Each comes raw and framed (phone or browser frame, transparent background), with overview sheets, a bilingual `captions.csv`, a README and a zip in `release/screenshots/`.
- **Defect found while preparing it and fixed:** the portal map never displayed in any browser. The production build exposes Leaflet's API only on `default`, so `L.map` was undefined and the map always fell back to "Map tiles are unavailable (offline)". New helper `leafletApi` with unit tests; portal tests 50/50.
- **Observed, not fixed:**
  - **Truncated labels:** the citizen app's case quick-action labels are cut off at 390 px width ("Documen…", "Evacuati…").
  - **Console errors:** the portal logs `Result given for 'casechanged' method but server is not expecting a result` from its SignalR handlers. This has no visible effect.
  - **Persistent notifications:** with a screen reader active, Flutter keeps in-app notifications that have an action open until they are dismissed (Flutter's accessibility behaviour).

## Continuation state / next steps
- Production-readiness work is listed in [docs/evaluation/PRODUCTION_ROADMAP.md](docs/evaluation/PRODUCTION_ROADMAP.md);
  open gaps in [docs/evaluation/KNOWN_LIMITATIONS.md](docs/evaluation/KNOWN_LIMITATIONS.md).
- Replace MinIO (images no longer public) with a maintained S3-compatible store or the file-system blob provider.
- Broaden automated UI coverage (embassy/evacuation/admin portal workspaces, chat voice notes, evacuation tracking, crash
  countdown) – currently covered at API level only.
- Before making the GitHub repository public: rewrite history to drop the old development password and test credential
  (item 7 above); the commits are already on the remote. A public deployment does not need this (the server generates its own secrets).

## Assumptions & open business decisions (not defects)
- Coverage is activated automatically on a recorded departure for every registered beneficiary (configurable); policy terms, limits,
  exclusions, SLA targets and the funding model of exceptional coverage are illustrative and require authorisation.
- Default insurer allocation = weighted pool (40/35/25 fictional insurers); single-insurer and round-robin are configurable.
- Non-critical acknowledgement SLA (300 s) is an additional demonstration target beyond the brief's list.
- Crash-confirmation timeout auto-creates a critical case (configurable) – mirrors common device behaviour; confirm/cancel per brief.
- Reopen window for closed cases: 30 days (configurable `Maakom:ReopenWindowDays`).
