# Deployment Guide (local evaluation)

For evaluators on other networks (a committee), see **[PUBLIC_DEPLOYMENT.md](PUBLIC_DEPLOYMENT.md)**. It covers a server with HTTPS
(`scripts/deploy-public.sh`) or a temporary link from this computer (`scripts/share-tunnel.*`).

## Prerequisites
- Docker Desktop (Windows/macOS) or Docker Engine + Compose v2 (Linux), ≥ 8 GB RAM for Docker, ~15 GB disk (the Flutter build image is large).
- Internet access for the first build (base images, NuGet/npm/pub packages). No .NET, Node, Flutter or PostgreSQL installation is needed.
- Free host port **8080** (change with `MAAKOM_HTTP_PORT` in `.env`).

## Start
```powershell
# Windows PowerShell
powershell -ExecutionPolicy Bypass -File scripts/setup.ps1     # generates .env with random secrets + demo password
powershell -ExecutionPolicy Bypass -File scripts/start.ps1     # docker compose up --build -d + health check
```
```bash
# Linux / macOS / WSL / Git Bash
./scripts/setup.sh && ./scripts/start.sh
```
Plain `docker compose up --build -d` also works (falls back to demo values if `.env` is missing). The first build takes ~10–20 min.

## URLs
| URL | Application |
|---|---|
| http://localhost:8080/ | Evaluation landing page (accounts, demo password, scenarios, live health) |
| http://localhost:8080/citizen/ | Citizen app (Flutter Web) |
| http://localhost:8080/portal/ | Operations, insurance, embassy, evacuation, governance and administration portals |
| http://localhost:8080/simulator | Integration simulator & notification delivery inbox (sysadmin) |
| http://localhost:8080/swagger | API documentation (authorize with client `Maakom_Swagger`) |
| http://localhost:8080/health/ready | Readiness (PostgreSQL, Redis, object storage) |

## Operations
| Task | Windows | Linux/macOS |
|---|---|---|
| Health verification | `scripts/health-check.ps1` | `./scripts/health-check.sh` |
| Stop (keep data) | `scripts/stop.ps1` | `./scripts/stop.sh` |
| Reset demo data (demo mode only) | `scripts/reset-demo.ps1` | `./scripts/reset-demo.sh` |
| Run tests | `scripts/test.ps1 [-Backend] [-Portal] [-Flutter] [-Scenarios] [-E2E]` | `./scripts/test.sh [--backend --portal --flutter --scenarios --e2e]` |
| Backup DB + documents | `scripts/backup.ps1` | `./scripts/backup.sh` |
| Remove everything | `scripts/cleanup.ps1 -Volumes` | `./scripts/cleanup.sh --volumes` |
| Build Android APK | `scripts/build-apk.ps1 [-ApiUrl http://10.0.2.2:8080]` | `./scripts/build-apk.sh [url]` |
| Logs | `docker compose logs -f api worker` | same |

## Configuration (`.env`)
See `.env.example`. Important: `MAAKOM_PUBLIC_URL` must equal the URL used in the browser (it is the OIDC issuer and the base
of redirect URIs). To open the apps from another device on the LAN, set `MAAKOM_EXTRA_ORIGINS=http://<host-ip>:8080` (and
`MAAKOM_CORS_ORIGINS` if a different origin calls the API) then `docker compose up -d`. The migrator re-registers the redirect URIs,
and the API drops its cached copies of them when it restarts.
`MAAKOM_DEMO_MODE=false` disables the landing page, simulator, SLA acceleration and the demo reset.
`MAAKOM_SHOW_DEMO_PASSWORD=false` keeps demo mode but removes the shared password from the landing and sign-in pages
(internet-facing deployments). `MAAKOM_FORWARD_LIMIT` is the number of proxies in front of the API: 1 (nginx) locally, 2 behind
the HTTPS front of a public deployment.
`MAAKOM_BRAND` selects the visual brand of every app: `maakum` (new, default) or `classic` (original). Change it, run
`docker compose up -d api worker` and reload the browser. Launcher/PWA icons follow at the next `docker compose build citizen`
or APK build. See [BRANDING.md](../product/BRANDING.md).

## Containers and start-up order
postgres, redis, minio (healthy) → migrator (migrations + seed, exits 0) → api (healthy) → worker; mock-services; portal; citizen;
proxy (publishes 8080; in a public deployment only on 127.0.0.1, behind the Caddy `edge` on 80/443). All long-running services restart automatically (`unless-stopped`) and have health checks.

## Troubleshooting
- **Port 8080 in use** → set `MAAKOM_HTTP_PORT` and `MAAKOM_PUBLIC_URL` accordingly, then `docker compose up -d`.
- **Login loops or "invalid redirect_uri"** → the browser URL differs from `MAAKOM_PUBLIC_URL`/extra origins.
- **Changed `.env` passwords after first start** → the database volume keeps the old password; run `scripts/cleanup -Volumes` then start again.
- **`migrator` failed** → `docker compose logs migrator`.
- **`quay.io/minio/minio…: 401 Unauthorized` on a new machine** → MinIO no longer publishes public images; copy the image from a
  machine that has it (`docker save` / `docker load`, see [PUBLIC_DEPLOYMENT.md](PUBLIC_DEPLOYMENT.md) step 4).
