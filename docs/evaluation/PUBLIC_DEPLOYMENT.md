# Public deployment for evaluators (HTTPS)

How to make the demonstration reachable from the internet, so that an evaluation committee can use it from their own
computers and phones. The platform stays a demonstration with synthetic data. Nothing here connects it to real government,
identity or insurance systems.

## Choose a route

| | **A. Server** (recommended) | **B. Tunnel from this computer** |
|---|---|---|
| Use it for | An evaluation that lasts days or weeks | A live session or a quick preview today |
| Address | Fixed: `https://<your-domain>`, or `https://<ip>.sslip.io` if you have no domain | Random `https://<words>.trycloudflare.com`; changes every time the tunnel starts |
| Availability | Always on | Only while this computer is on, awake and online |
| Cost | A cloud server (roughly US$10–60 a month for 4 vCPU / 8 GB, depending on provider) | Free; no account |
| Android app | Build once for the fixed address | Rebuild after every new link |
| Command | `./scripts/deploy-public.sh <domain>` on the server | `scripts/share-tunnel.ps1` (Windows) or `./scripts/share-tunnel.sh` |

Both routes give a real HTTPS certificate. Both hide the shared demo password on the public pages; send it to the evaluators separately.

## A. Server with HTTPS

### 1. Create the server
- **Size.** Linux (Ubuntu 24.04 LTS recommended), **4 vCPU, 8 GB RAM, 60 GB disk**. Building the images needs the memory and disk; the Flutter build image alone is about 10 GB. When running, the stack uses about 1.5 GB of RAM.
- **Firewall.** Open inbound TCP **22** (SSH), **80** and **443**. Port 80 is needed for the certificate and the HTTP-to-HTTPS redirect. Do **not** open 8080.
- **Region.** Choose one close to the evaluators for responsiveness. All data is synthetic, so no data-residency rule applies.

### 2. Point a name at it
- **With a domain:** create an **A record**, e.g. `maakom.example.org` → the server's public IPv4 address, and wait until it resolves.
- **Without a domain:** skip this step and use `auto`. The script then uses `<ip-with-dashes>.sslip.io`, a free public DNS service that resolves to the IP inside the name.

### 3. Install Docker and get the code
```bash
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker $USER && newgrp docker
git clone <your repository URL> maakom && cd maakom
```
For a private repository, clone with a GitHub access token or a deploy key. Alternatively, copy the folder with `scp` (without `.env` and `release/`).

### 4. Copy the object-storage image
MinIO no longer publishes public images: `quay.io` and Docker Hub refuse anonymous pulls. Copy the image from a computer
where the stack already runs:
```bash
docker save quay.io/minio/minio:RELEASE.2025-09-07T16-13-09Z | gzip > minio-image.tar.gz      # on that computer
scp minio-image.tar.gz <user>@<server>:                                                        # copy it over
gunzip -c ~/minio-image.tar.gz | docker load                                                    # on the server
```
Alternatively, set `MAAKOM_MINIO_IMAGE` in `.env` to an S3-compatible MinIO image you can pull. The deploy script stops
with these instructions if the image is missing.

### 5. Deploy
```bash
./scripts/deploy-public.sh maakom.example.org     # or: ./scripts/deploy-public.sh auto
```
The script:
1. **Checks prerequisites:** Docker, and Compose 2.24 or later.
2. **Creates secrets:** `.env` gets new random secrets and a new demo password. These differ from your local ones.
3. **Sets the public mode in `.env`:**

   | Setting | Value |
   |---|---|
   | `MAAKOM_DOMAIN` | the name |
   | `MAAKOM_PUBLIC_URL` | `https://<domain>` |
   | `MAAKOM_FORWARD_LIMIT` | `2` |
   | `MAAKOM_SHOW_DEMO_PASSWORD` | `false` |
   | `COMPOSE_FILE` | `docker-compose.yml:docker-compose.public.yml` |
4. **Builds and starts everything.** This adds the Caddy HTTPS front `edge`, which gets the certificate automatically. The first build takes 10–20 minutes.
5. **Waits and checks:** it waits for `https://<domain>/health/ready` and then runs the health check.

Because `COMPOSE_FILE` is in `.env`, every later `docker compose …` command and every script in `scripts/` includes the HTTPS front automatically. Run the script again after `git pull` to update; data and secrets are kept.

### 6. Android app for the evaluators
Build the APK on any machine with Docker (your own computer is fine):
```
scripts/build-apk.ps1 -ApiUrl https://maakom.example.org      # Windows
./scripts/build-apk.sh https://maakom.example.org             # Linux/macOS
```
It produces `release/android/maakom-citizen-demo.apk`. Copy that file into `release/android/` on the server
(`scp release/android/maakom-citizen-demo.apk <user>@<server>:maakom/release/android/`). Evaluators can then install it from
`https://<domain>/downloads/maakom-citizen-demo.apk`. It is debug-signed, so phones ask to allow installation from that
source. No plain-HTTP exception is added, because the address is HTTPS.

## B. Temporary link from this computer (Cloudflare quick tunnel)

Start the local stack first (`scripts/start.ps1`), then run:
```
scripts/share-tunnel.ps1            # Windows PowerShell
./scripts/share-tunnel.sh           # Git Bash / Linux / macOS
```
The script:
1. **Starts the tunnel:** it starts a `cloudflared` container (`docker-compose.tunnel.yml`) and reads the link it prints.
2. **Points the platform at the link:** this covers the sign-in issuer, the redirect addresses and the links. The settings go in `.env.tunnel`, so `.env` is not changed.
3. **Checks the link:** it waits until the link answers and checks the sign-in issuer.

To end sharing, run `scripts/share-tunnel.ps1 -Stop` (or `./scripts/share-tunnel.sh --stop`). The platform then returns to `http://localhost:8080`.

Notes:
- While the link is active, use it on this computer too. The portal's sign-in issuer is the link, so `localhost` sign-in fails until `-Stop`.
- After Docker or the computer restarts, the tunnel gets a **new** link. Run the script again and send the new link.
- Cloudflare's quick tunnels are meant for testing and previews and have no uptime guarantee. For a committee working over several days, use route A.

## What to send the evaluators

Send the shared demonstration password (`MAAKOM_DEMO_PASSWORD` in the server's `.env`) in a separate message from the link.

```
Subject: MA'AKOM demonstration – evaluation access

Link: https://maakom.example.org/
The shared sign-in secret for every demonstration account follows in a separate message.

1. Open the link. The page lists the applications, the demonstration accounts and the evaluation scenarios.
2. Citizen app: /citizen/  – sign in with a national ID through the simulated Nafath flow (nothing else needed),
   e.g. 1000000002, then press "Approve in simulated Nafath app".
3. Portals: /portal/ – e.g. ops.officer (operations); all accounts and their roles are listed on the landing page.
4. Android app (optional): https://maakom.example.org/downloads/maakom-citizen-demo.apk
All people, hospitals, insurers and cases are synthetic. No real messages are sent.
```
Check the account names against the landing page of your deployment before sending.

## Security of an internet-facing demonstration

- **Synthetic data only.** No real personal data may be entered. The landing page and the sign-in page state that the platform is a demonstration.
- **One shared password.** Anyone who has it can sign in as any demonstration account, including the system administrator. The administrator can change settings and reset the demo data. Share the password only with the evaluators. To change it, edit `MAAKOM_DEMO_PASSWORD` in `.env`, then run `./scripts/reset-demo.sh --yes` (the reset re-seeds the accounts).
- **Hidden password.** With `MAAKOM_SHOW_DEMO_PASSWORD` set to `false`, the password appears on no public page. Account names stay visible so that evaluators can find them.
  - **To show it instead:** set `MAAKOM_SHOW_DEMO_PASSWORD` to `true` in the server's `.env`, then run `docker compose up -d`. The sign-in page then shows the password, and clicking a demo account fills in both the username and the password.
  - **Consequence:** anyone who opens the site can then sign in. The deploy script hides the password only on the first deployment; later runs keep the value in `.env`.
- **Demonstration mode stays on.** The integration simulator, demo reset and accelerated SLA clocks are part of the evaluation. API documentation (`/swagger`) is public, but every API call needs sign-in.
- **TLS terminates at Caddy.** It redirects HTTP to HTTPS and sends HSTS. Plain HTTP on 8080 listens only on the server itself (`127.0.0.1`).
- **Rate limits are per visitor.** With `MAAKOM_FORWARD_LIMIT` at `2`, the API counts each visitor's own address, not Caddy's.
- **Not production hardening.** There is a single server, no WAF, no backups off the server, and no penetration test. See [PRODUCTION_ROADMAP.md](PRODUCTION_ROADMAP.md) and [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md).
- **Afterwards.** Stop the stack (`./scripts/stop.sh`) or delete the server, so that it stops costing money and stops being reachable.

## Operations on the server

| Task | Command |
|---|---|
| Health | `./scripts/health-check.sh` (uses the public HTTPS address) |
| Reset demo data between evaluation sessions | `./scripts/reset-demo.sh --yes` |
| Logs | `docker compose logs -f api worker edge` |
| Update to a newer version | `git pull && ./scripts/deploy-public.sh <domain>` |
| Backup | `./scripts/backup.sh` |
| Stop / start | `./scripts/stop.sh` / `docker compose up -d` |

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| The script waits, then fails; `edge` logs show certificate errors | The DNS name does not point at the server yet, or ports 80/443 are closed (cloud firewall *and* `ufw`). Fix it, then run the script again. |
| Sign-in shows "The specified 'redirect_uri' is not valid" | The browser address differs from `MAAKOM_PUBLIC_URL`. Use exactly the address the script printed. |
| A tunnel link stopped working | The computer slept or restarted, so the link changed. Run `share-tunnel` again. |
| The build stops with "killed" or "no space left" | The server is too small. 8 GB RAM and 60 GB disk are needed for the build. |
| `docker compose` says `!override` is unknown | Compose is older than 2.24. Install the current Docker Engine (step 3). |
| `quay.io/minio/minio…: 401 Unauthorized` | MinIO images are no longer public. Copy the image (step 4). |

## How this was verified

**Tested:** the public setup was rehearsed on the development computer. That rehearsal used `docker-compose.public.yml` with the same settings, but a self-issued certificate on `https://localhost:8443`, because ports 80/443 were taken. Results:
- **Discovery:** `https://` endpoints with the matching issuer.
- **HSTS:** the header is present.
- **Password hidden:** the landing and sign-in pages do not contain it.
- **Sign-in:** authorization code + PKCE passes for the portal, citizen web and mobile clients.
- **Suites:** API scenarios 10/10; Playwright browser suite 20/20, including live updates over secure WebSockets.
- **Visitor addresses:** the API recorded the visitors' addresses, not those of the proxies.

**Tested on a real server:** route A was then run on a Google Cloud VM (2 vCPU / 8 GB, Ubuntu 24.04, Doha) with an
`<ip>.sslip.io` name. The first build took about 10 minutes. Results:
- **Certificate:** issued by Let's Encrypt. HTTP redirects to HTTPS, and port 8080 is closed to the internet.
- **Suites:** from another computer over the internet, PKCE 3/3, scenarios 10/10 and Playwright 20/20 passed. Two first attempts failed on that computer's unstable connection and passed on re-run.
- **Android app:** the APK download from `/downloads/` works.

That deployment also found the two fresh-machine problems that are now fixed or documented: the `worker` image pull, and the MinIO image (step 4).

**Not tested:** the Cloudflare tunnel was not executed. Its script was checked for syntax, and its link detection was checked against cloudflared's output format.

To repeat the rehearsal:
1. Add a third compose file that publishes `8443:8443` for `edge`.
2. Use the public settings from step 5 with `localhost:8443` as the domain, and keep the demo password hidden.
3. Run Playwright in the `edge` container's network with `MAAKOM_BASE_URL` set to `https://localhost:8443` and `MAAKOM_E2E_IGNORE_HTTPS_ERRORS` set to `1`.
