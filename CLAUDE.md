# CLAUDE.md – MA'AKOM working guide

MA'AKOM (معكم) – demonstration of a proposed national medical-emergency & evacuation platform for Saudi citizens abroad.
Synthetic data only; never claim real government/insurer connectivity, endorsement or production readiness.
**`IMPLEMENTATION_STATUS.md` is the authoritative progress record – read it first and keep it updated.**

## Layout
- `backend/` – .NET 10 + ABP 10.7.1 modular monolith (`Maakom.slnx`).
  - `src/Maakom.Domain.Shared` enums/consts/localisation · `src/Maakom.Domain` aggregates, state machines, domain services ·
    `src/Maakom.Application.Contracts` DTOs + permissions · `src/Maakom.Application` app services, seeding, workers, outbox ·
    `src/Maakom.EntityFrameworkCore` DbContext + migrations · `src/Maakom.HttpApi.Host` host (OpenIddict, SignalR, webhooks, login
    + landing pages) · `src/Maakom.DbMigrator` (migrate / reset-demo)
  - `integrations/Maakom.Integrations.Abstractions` provider contracts + webhook signing · `integrations/Maakom.Integrations.Mock` HTTP adapters
  - `test/Maakom.UnitTests` · `test/Maakom.IntegrationTests` (WebApplicationFactory + Testcontainers PostGIS)
- `mock-services/` – simulated external systems (minimal API, signed webhooks back to the API).
- `web/maakom_portal/` – Angular 22 administrative portals (all workspaces + integration simulator).
- `mobile/maakom_flutter/` – Flutter citizen app (Android/iOS/Web; Flutter runs in Docker image `instrumentisto/flutter:3.41.6-androidsdk36-r0`).
- `infrastructure/reverse-proxy/nginx.conf` – single origin :8080. `docker-compose.yml` – full stack.
  Internet-facing: `docker-compose.public.yml` + `infrastructure/edge/Caddyfile` (HTTPS front, `scripts/deploy-public.sh`) or
  `docker-compose.tunnel.yml` (Cloudflare quick tunnel, `scripts/share-tunnel.*`); guide docs/evaluation/PUBLIC_DEPLOYMENT.md.
- `tests/end-to-end/api-scenarios` (Python stdlib scenario suite S1–S10, PKCE check, persistence check) · `tests/end-to-end/playwright` · `tests/load`.
- `scripts/` – setup/start/stop/health-check/reset-demo/test/backup/cleanup/build-apk (`.ps1` and `.sh`).
- `docs/` – product (incl. BRANDING.md), architecture (+ADRs), business workflows, api (FRONTEND_CONTRACT.md, openapi.json), security, evaluation.
- `branding/` – brand kit (SVG marks, favicons, `render_icons.py` for the PNG icon sets).
- `tools/demo-video/` – product demonstration video (Playwright recording + ffmpeg); `scripts/make-demo-video.*` → `release/video/`.

## Commands
- Build backend: `cd backend && dotnet build Maakom.slnx` (use `-c Release` while a dev API is running from bin/Debug).
- Unit tests: `dotnet test backend/test/Maakom.UnitTests -c Release`; integration: `dotnet test backend/test/Maakom.IntegrationTests -c Release` (needs Docker).
- New migration: `cd backend && dotnet tool restore && dotnet ef migrations add <Name> --project src/Maakom.EntityFrameworkCore --startup-project src/Maakom.EntityFrameworkCore --output-dir Migrations`.
- Full stack: `./scripts/setup.sh && docker compose up --build -d` → http://localhost:8080 ; health: `./scripts/health-check.sh`.
- Scenarios against stack: `./scripts/test.sh --scenarios` (or run `tests/end-to-end/api-scenarios/run_scenarios.py` with `MAAKOM_BASE_URL`, `MAAKOM_DEMO_PASSWORD`, `MAAKOM_TEST_CLIENT_SECRET`).
- Other suites: `./scripts/test.sh --portal` (Angular vitest), `--flutter` (analyze + tests + headless integration), `--e2e` (Playwright vs stack).
  All run in containers (host Node is too old for Angular CLI 22; no local Flutter). `node_modules` live in named volumes
  (`maakom_portal_node`, `maakom_pw_node`) – never `npm ci` into the bind mount.
- Git Bash on Windows: `scripts/common.sh` wraps `docker` with `MSYS_NO_PATHCONV=1` (never export it globally – native curl then
  breaks on `-o /dev/null`); for ad-hoc `docker run -w /x` prefix the command the same way and mount `$(pwd -W)`.
- After changing the portal or citizen app: `docker compose build portal|citizen && docker compose up -d portal|citizen`.
- Reverse proxy: every proxied `location` must set `Host`/`X-Forwarded-*` itself (nginx does not inherit `proxy_set_header`
  into a location that declares its own) – OpenIddict builds discovery URLs from the forwarded host. Use
  `$maakom_forwarded_proto` (keeps a TLS front's `https`), never `$scheme`.
- OIDC client registrations (redirect URIs from `MAAKOM_PUBLIC_URL`/extra origins) are written by the migrator to the DB only;
  the API clears their Redis cache at start-up – changing the public URL needs `docker compose up -d migrator api worker`.

## Conventions
- All business rules and state transitions live in the backend (`CaseStateMachines`, aggregates, `CaseWorkflowManager`); clients use `allowedActions`.
- Every case access goes through `CaseAccessPolicy` (out of scope → 404). New actions: permission attribute + `GetCaseForActionAsync`.
- Side effects to external systems → `OutboxWriter`; inbound → `InboundIntegrationService` (inbox dedup) behind signed webhooks.
- Shared Apply* methods on app services must be `[RemoteService(false)]`. Parameter named `id` for clean routes.
- Background updates must not bump concurrency stamps (use `IExternalReferenceWriter`-style conditional updates).
- Enums are strings in JSON. Dates UTC. Bilingual fields `*En`/`*Ar`.
- Brand (`MAAKOM_BRAND` = `maakum` default | `classic`, served at `GET /api/app/branding`): never hard-code brand colours or the
  product name in UI code – use tokens (`var(--mk-*)` / `var(--primary)`, `Brand.*`, `BRAND` token, `{brand}` in portal i18n,
  `Brand.nameEn` in Flutter strings). New brand → follow docs/product/BRANDING.md (all clients + icons).
- Never write secrets into files (a hook blocks literals like passwords/tokens); read them from env/.env.
- Commit with the attribution trailer given in the session instructions.
