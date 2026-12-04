# MA'AKOM · معكم

**معك أينما كنت · With you, wherever you are.**

A working demonstration of a proposed **national medical emergency insurance and evacuation platform** for Saudi citizens
travelling abroad: a citizen app with SOS, a national operations centre CRM, insurer/assistance, embassy, evacuation, governance
and administration portals, and an integration simulator – all on one backend and database.

> ⚠️ **Demonstration environment.** All people, organisations, cases and amounts are synthetic or fictional. External systems
> (border control, national identity, insurers, hospitals, evacuation providers, messaging gateways) are **simulated**. Nothing here
> is an approved national insurance policy, an operational government service, or claims government endorsement.

## Quick start (only Docker required)

```bash
./scripts/setup.sh && ./scripts/start.sh            # Linux / macOS / WSL / Git Bash
```
```powershell
powershell -ExecutionPolicy Bypass -File scripts/setup.ps1
powershell -ExecutionPolicy Bypass -File scripts/start.ps1
```
or simply `docker compose up --build -d`. Then open **http://localhost:8080** – the evaluation landing page lists every
application, the demo accounts, the generated demo password, the scenarios and live system health.

| URL | |
|---|---|
| http://localhost:8080/citizen/ | Citizen app (Flutter Web – Arabic by default) |
| http://localhost:8080/portal/ | Operations · Insurance & assistance · Embassy · Evacuation · Governance · Administration |
| http://localhost:8080/simulator | Integration simulator & notification delivery inbox |
| http://localhost:8080/swagger | API documentation |

Step-by-step evaluation instructions: **[EVALUATION_GUIDE.md](EVALUATION_GUIDE.md)**.

**Evaluators elsewhere (e.g. a committee):** put the demonstration on the internet with HTTPS. Either run
`./scripts/deploy-public.sh <domain>` on a Linux server, or run `scripts/share-tunnel.ps1` for a temporary link from this computer.
See [docs/evaluation/PUBLIC_DEPLOYMENT.md](docs/evaluation/PUBLIC_DEPLOYMENT.md).

**Presentation video:** `scripts/make-demo-video.ps1` (or `.sh`) records the real apps side by side, with bilingual captions,
into `release/video/` (an MP4 for PowerPoint plus one clip per chapter). See [tools/demo-video/README.md](tools/demo-video/README.md).

**Brand:** the apps use the new MA'AKUM identity by default. Set `MAAKOM_BRAND=classic` in `.env` and run
`docker compose up -d api worker` to switch back to the original MA'AKOM identity ([docs/product/BRANDING.md](docs/product/BRANDING.md)).

## Demo accounts (password on the landing page / in `.env` → `MAAKOM_DEMO_PASSWORD`)

| Account | Role |
|---|---|
| `citizen.demo`, `citizen.france`, `citizen.uk`, `citizen.turkiye`, `citizen.thailand`, `citizen.family` | Citizens (different travel/coverage situations) |
| `ops.officer`, `ops.officer2`, `ops.supervisor` | National Operations Centre |
| `insurer.gsi`, `insurer.gsi.supervisor`, `insurer.nca`, `insurer.rst` | Fictional insurers |
| `assistance.gap` | Fictional international assistance provider |
| `embassy.paris`, `embassy.london`, `embassy.ankara` | Embassy officers (jurisdiction-scoped) |
| `evac.coordinator`, `medical.reviewer` | Medical evacuation |
| `governance`, `exceptional.approver`, `auditor` | Governance & oversight |
| `sysadmin` | Administration & integration simulator |

## Architecture

```mermaid
flowchart LR
  A[Flutter app<br/>Android · iOS · Web] --> P[nginx :8080]
  B[Angular portals] --> P
  P --> API[ASP.NET Core 10 + ABP 10.7<br/>OpenIddict · REST · SignalR]
  W[Worker<br/>outbox · SLA · notifications] --> DB
  API --> DB[(PostgreSQL + PostGIS)]
  API --> R[(Redis)]
  API --> S3[(MinIO)]
  W --> M[mock-services<br/>simulated external systems]
  M -->|signed webhooks| API
```
Modular monolith with 19 business modules, six coordinated case state machines, transactional outbox/inbox, persistent SLA engine,
resource-level authorisation (citizen / insurer / embassy isolation), bilingual Arabic/English UIs.
Details: [docs/architecture/ARCHITECTURE.md](docs/architecture/ARCHITECTURE.md).

## Repository

| Path | Content |
|---|---|
| `backend/` | .NET solution (`Maakom.slnx`): domain, application, EF Core, API host, DB migrator, integration contracts & adapters, tests |
| `mock-services/` | Integration simulator (simulated border control, identity, insurers, hospitals, evacuation, gateways) |
| `web/maakom_portal/` | Angular administrative portals |
| `mobile/maakom_flutter/` | Flutter citizen app (Android, iOS, Web) |
| `infrastructure/` | Reverse proxy configuration |
| `tests/` | API scenario suite, Playwright E2E, load test |
| `scripts/` | setup · start · stop · health-check · reset-demo · test · backup · cleanup · build-apk (`.ps1` + `.sh`) |
| `docs/` | product, architecture & ADRs, workflows, API contract, security, evaluation guides |

## Testing

`./scripts/test.sh` (or `scripts/test.ps1`) runs every suite in containers; select with `--backend` (xUnit unit + integration),
`--portal` (Angular unit), `--flutter` (analyze + unit/widget + headless integration), `--scenarios` (mandatory scenarios S1–S10
+ PKCE sign-in against the running stack) and `--e2e` (Playwright browser tests against the running stack). Results are written
to `test-results/`; the recorded evidence of this delivery is in [TEST_REPORT.md](TEST_REPORT.md). Android APK:
`./scripts/build-apk.sh` → `release/android/maakom-citizen-demo.apk` ([mobile build guide](docs/evaluation/MOBILE_BUILD_GUIDE.md)).

## Documentation
[PRD](docs/product/PRD.md) · [SRS](docs/product/SRS.md) · [Traceability](docs/product/TRACEABILITY_MATRIX.md) ·
[Architecture](docs/architecture/ARCHITECTURE.md) · [ADRs](docs/architecture/adr/README.md) · [Domain model](docs/architecture/DOMAIN_MODEL.md) ·
[Workflows](docs/business/WORKFLOWS.md) · [Integrations](docs/architecture/INTEGRATION_ARCHITECTURE.md) · [API contract](docs/api/FRONTEND_CONTRACT.md) ·
[Security](docs/security/SECURITY_ARCHITECTURE.md) · [Permissions](docs/security/PERMISSIONS_MATRIX.md) · [Deployment](docs/evaluation/DEPLOYMENT_GUIDE.md) ·
[Public deployment for evaluators](docs/evaluation/PUBLIC_DEPLOYMENT.md) ·
[Mobile build](docs/evaluation/MOBILE_BUILD_GUIDE.md) · [Branding](docs/product/BRANDING.md) · [Known limitations](docs/evaluation/KNOWN_LIMITATIONS.md) ·
[Production roadmap](docs/evaluation/PRODUCTION_ROADMAP.md) · [Implementation status](IMPLEMENTATION_STATUS.md) · [Security policy](SECURITY.md)
