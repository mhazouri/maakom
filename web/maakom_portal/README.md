# MA'AKOM administrative portals (Angular)

One Angular 22 application that hosts every administrative workspace of the MA'AKOM demonstration. The workspace and the
navigation a user sees follow the roles and permissions returned by the API; every business rule, state transition and
access decision stays in the backend (the portal renders the `allowedActions` the server sends for each case).

> Demonstration software with synthetic data. It does not connect to any real government, insurer or hospital system.

## Workspaces

| Route | Workspace | Typical roles |
|---|---|---|
| `/operations`, `/operations/inbox`, `/operations/new-case` | National Operations Centre: live dashboard, live emergency inbox, case creation | OperationsOfficer, OperationsSupervisor |
| `/cases/:id` | Case workspace (overview, timeline, communication, documents, notes, evacuation, SLA & audit) | all case roles, filtered server-side |
| `/insurance` | Insurer / international assistance: referrals, acceptance, hospital coordination, GOP issue + PDF | InsuranceOfficer, InsuranceSupervisor, InternationalAssistanceOfficer |
| `/embassy` | Embassy: jurisdiction dashboard, unidentified-patient cases, consular assistance | EmbassyOfficer |
| `/evacuation` | Medical evacuation board: fit-to-fly, financial approval, provider, segments, milestones | MedicalEvacuationCoordinator, MedicalReviewer |
| `/governance` | Insurance Authority: KPIs, SLA compliance, escalations, exceptional coverage, CSV/PDF reports | GovernanceReviewer, ExceptionalCoverageApprover, Auditor |
| `/admin` | System administration: users, organisations, permission matrix, settings, SLA policies, insurers, templates, hospitals, exchange rates | SystemAdministrator |
| `/simulator` | Integration simulator: border events, partner responses, crash events, notification inbox, integration log, outbox, SLA acceleration, demo reset | SystemAdministrator (demo mode only) |

## Structure

```
src/app/
  core/      api clients (typed, one per backend area), auth (OIDC code + PKCE, guards, session/permissions),
             config (runtime config.json), http (bearer + Accept-Language + ABP error handling), i18n (en/ar, RTL),
             nav (permission-driven navigation), realtime (SignalR hub + notification centre), ui, util
  features/  admin, cases, embassy, evacuation, governance, insurance, operations, simulator
  layout/    shell (sidebar, top bar, demo banner, language switch, notifications bell), welcome/forbidden/not-found pages
  shared/    dialog (confirm + generic form dialog), viz (Chart.js charts, Leaflet map with offline fallback), ui, pipes
src/i18n/    en.json, ar.json – identical key sets (checked by a unit test)
public/assets/config.json  runtime configuration (no rebuild needed to change it)
```

## Runtime configuration (`public/assets/config.json`)

| Key | Default | Meaning |
|---|---|---|
| `apiBaseUrl` | `""` | API origin; empty = same origin as the portal (the reverse proxy serves both at `http://localhost:8080`) |
| `authority` | `""` | OpenID Connect issuer origin; empty = same origin |
| `clientId` | `Maakom_Portal` | public client registered by the API seeder (authorization code + PKCE, no client secret) |
| `requireHttps` | `remoteOnly` | HTTPS is required for OIDC except on `localhost`; set `false` only when a demo is reached over plain HTTP by IP/host name |

## Build, run and test

The supported way is Docker (the repository's `docker compose up --build -d` builds the `portal` image and serves it under
`/portal/` behind the reverse proxy). For development, Node **24.15 or newer** is required by Angular CLI 22:

```bash
npm ci
npx ng serve                       # http://localhost:4200 – set apiBaseUrl/authority in public/assets/config.json to the API origin
npx ng build --configuration production --base-href /portal/
npx ng test --watch=false          # vitest unit tests
```

Without a suitable local Node, use the repository script, which runs the tests in `node:24.20.0` with `node_modules` in a
named Docker volume:

```bash
./scripts/test.sh --portal         # Windows: scripts/test.ps1 -Portal
```

Browser end-to-end tests of the portal against the full stack are in `tests/end-to-end/playwright`
(`./scripts/test.sh --e2e`).

## Conventions

- Standalone components, signals, functional guards/interceptors. `inject()` only in injection contexts (never after an
  `await`; see `core/auth/guards.spec.ts`).
- Every user-visible string goes through `I18nService` (`'key' | t`); Arabic switches the document to `dir="rtl"`.
- Stable `data-testid` attributes on interactive elements and key regions (used by the Playwright suite).
- Case access errors from the API (404 for out-of-scope cases) render a neutral "Case not found" page, never data.
