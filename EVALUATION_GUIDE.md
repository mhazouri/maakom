# MA'AKOM – Evaluation Committee Guide

This guide lets technical and non-technical evaluators run the platform locally and execute the ten mandatory scenarios.
Everything runs in Docker; no .NET, Angular, Flutter or PostgreSQL installation is needed.

> All data is synthetic. External systems are simulated. Nothing represents an approved policy or an operational service.

## 1. Start the platform (≈15 minutes the first time)

1. Install and start **Docker Desktop** (Windows/macOS) or Docker Engine with Compose (Linux).
2. Open a terminal in the repository folder and run:
   - Windows: `powershell -ExecutionPolicy Bypass -File scripts/setup.ps1` then `powershell -ExecutionPolicy Bypass -File scripts/start.ps1`
   - Linux/macOS: `./scripts/setup.sh && ./scripts/start.sh`
3. The script prints the URLs and the **demo password** (also shown on the landing page). Health can be re-checked any time with
   `scripts/health-check.ps1` / `./scripts/health-check.sh`.
4. Open **http://localhost:8080** – the evaluation landing page.

Tip: use two browser windows (or one normal + one private window) so that the citizen and the operations officer are signed in
at the same time, and watch updates arrive in real time.

## 2. Applications and sign-in

| Application | URL | How to sign in |
|---|---|---|
| Citizen app | http://localhost:8080/citizen/ | "Sign in" → server sign-in page → username/password **or** "National ID (Nafath – simulated)" (e.g. 1000000002 → "Approve in simulated Nafath app") |
| Portals | http://localhost:8080/portal/ | username/password; the workspace opens according to the role |
| Integration simulator | http://localhost:8080/simulator | `sysadmin` |
| API (Swagger) | http://localhost:8080/swagger | "Authorize" → client `Maakom_Swagger` |

Accounts: see the landing page (all share the demo password). Citizens: `citizen.demo` (at home, coverage inactive),
`citizen.france` (in France, active), `citizen.uk` (in the UK, active case), `citizen.turkiye` (no coverage), `citizen.thailand`
(crash detection consent), `citizen.family` (may follow Abdullah's cases).

## 3. Mandatory scenarios

### Scenario 1 – Automatic insurance activation
1. Citizen app → sign in as **citizen.demo** → Home shows insurance status **Inactive**.
2. Portal → sign in as **sysadmin** → **Integration simulator** → tab **Border & citizens**: select *Abdullah Al-Harbi*, direction
   *Departure*, country *France* → **Send border event**.
3. The event appears in *Border events received* as *Processed* with the new coverage certificate (signed webhook →
   deduplication → travel record → coverage).
4. Citizen app: the insurance card turns **Active** (certificate number, insurer, validity, destination) and a notification
   "Travel coverage activated" arrives (real time; pull to refresh if the app was in background).
5. Optional: re-send the same event id or delivery count 2 → shown once (duplicate ignored); send an *Arrival* → coverage ends after the grace period.

### Scenario 2 – Emergency SOS in France
1. Citizen app as **citizen.france** → press the red **SOS** → confirm (choose a category, optionally describe, allow location).
   The app shows "Received by MA'AKOM" with the reference **MAK-2026-…** only after the server confirms persistence.
2. Portal as **ops.officer** → Operations → **Live inbox**: the new request appears without refreshing (highlighted).
3. Open the case → **Acknowledge** → **Assign** (choose yourself) → tab **Communication**: send a message to the citizen; reply
   from the citizen app (case → Messages).
4. **Verify coverage** → *Eligible*; **Refer to insurer** (Gulf Shield Insurance – fictional).
5. Portal as **insurer.gsi** (second window) → Insurance → the case → **Acknowledge** → **Accept**.
6. Back as ops (or insurer): **Select hospital** (nearest partner hospitals by GPS) → the hospital accepts: either **Record hospital
   response** (*accept*) or Simulator → **Partner responses** → *Hospital response* → *accept* (signed hospital webhook).
7. **Request GOP** (amount + currency); as insurer **Issue GOP** → download the PDF (watermarked *DEMO – NOT A VALID FINANCIAL GUARANTEE*).
8. Update treatment (Admitted → Under treatment → Discharged). The citizen timeline shows each step; notifications arrive.
9. Ops: **Resolve** (summary) → **Close**.

### Scenario 3 – Medical evacuation
1. On an active, insurer-accepted case (e.g. continue scenario 2 before closing, or the seeded evacuation cases on the Evacuation board):
   **Request evacuation** (reason, air ambulance, escort).
2. **medical.reviewer** → Evacuation → record **fit-to-fly** (clinician name/licence – the platform records, it does not decide).
3. **insurer.gsi** → record **financial approval** → evacuation becomes *Approved*.
4. **evac.coordinator** → assign provider (e.g. SkyCare – fictional), confirm **receiving hospital in Saudi Arabia**, add **segments**
   (ground ambulance → air ambulance → ground ambulance, across countries) → **Schedule**.
5. Record progress: patient picked up → in transit → arrived in Saudi Arabia → handover → completed (or Simulator → **Partner
   responses** → evacuation update).
6. Citizen app → case → **Evacuation tracking** shows segments, ETA and the latest update in real time.
7. Ops: resolve and close the case.

### Scenario 4 – Unconscious citizen
1. Portal as **embassy.london** → Embassy → **New case** → mode *Unidentified*, country United Kingdom, hospital, description → Create.
   (A country outside the jurisdiction is refused.)
2. **ops.officer** sees it in the live inbox → Acknowledge → **Identify patient** with national ID `1000000010` (synthetic) → continue
   the normal workflow (coverage, referral …).
3. Embassy officer sees authorised updates (no medical documents, no GOP) and can **Record consular assistance** and message operations.

### Scenario 5 – Exceptional coverage
1. Citizen app as **citizen.turkiye** → SOS (Istanbul).
2. **ops.officer** → acknowledge, assign → **Verify coverage** → *Ineligible* (no recorded departure). Emergency handling continues.
3. **Request exceptional coverage** (reason, justification, estimated amount, optional supporting documents).
4. **exceptional.approver** → Governance → **Exceptional coverage** queue → open → Start review → **Approve** or **Reject** with a
   reason, approved amount and authorisation reference.
5. The case coverage becomes *Exceptional approval* (or stays *Ineligible*); the officer is notified; **Audit** (as `auditor` or
   `ops.supervisor`) shows the full trail.

### Scenario 6 – SLA breach
1. Simulator (sysadmin) → **SLA acceleration ×60** (demonstration only; 1-minute critical acknowledgement becomes 1 second).
2. Citizen app (any citizen) → SOS with *life-threatening* ticked (Critical) – do **not** acknowledge it.
3. Within a few seconds the SLA worker marks *Critical acknowledgement* **Breached**, creates an **escalation** and notifies
   **ops.supervisor** (bell + delivery inbox e-mail/SMS).
4. Governance dashboard (as **governance**) shows the increased SLA breach count / reduced compliance.
5. Set acceleration back to ×1.

### Scenario 7 – Offline SOS and recovery
1. Citizen app (web) → open browser DevTools → Network → **Offline** (or disconnect Wi-Fi).
2. Press SOS and confirm → the app shows **"Saved on this device – not yet received by the operations centre"**.
3. Go back **Online** → the app sends it automatically (same request id) → **"Received by MA'AKOM"** with the reference.
4. Recovery after restart (optional): repeat steps 1–2, close the tab while still offline, reconnect, reopen
   http://localhost:8080/citizen/ → the request saved on the device is restored and sent. (Reloading *while* offline is not
   possible – the browser cannot load the app without a network.)
5. Operations inbox shows exactly **one** new case per request (the server deduplicates retries).

### Scenario 8 – Simulated accident detection
1. Citizen app as **citizen.thailand** → **More** → *Crash detection (simulated)*: consent is on (the screen states the
   honest platform limitations).
2. Simulator → **Border & citizens**: select *Huda Al-Shamrani* → **Crash detection** → **Trigger crash** → the citizen app
   shows a full-screen "Are you OK?" countdown.
3. **I'm OK – cancel** → no case is created. Trigger again → **I need help** → an emergency case (source *Crash detection*) is created
   and appears in the operations inbox.

### Scenario 9 – Security and data isolation
Automated: `scripts/test.ps1 -Backend -Scenarios -E2E` (or `./scripts/test.sh --backend --scenarios --e2e`). Manual spot checks:
- As **citizen.france**, open `http://localhost:8080/citizen/` and try the URL of citizen.uk's case → not found.
- As **insurer.gsi** open a case referred to Najd Care (from `insurer.nca`) by URL → not found.
- As **embassy.paris** open a UK case by URL → not found; GOP and medical documents are not visible to embassies.
- As **ops.officer** the "Issue GOP" and "Approve exceptional coverage" actions do not exist and the API returns 403.

### Scenario 10 – Persistence and recovery
1. Create a case, exchange messages and upload a document (citizen app → case → documents).
2. `docker compose restart api worker postgres redis minio` (or `scripts/stop` + `scripts/start -NoBuild`).
3. Sign in again: the case, timeline, messages and document are intact; pending integration work resumes (Simulator → Outbox empty).
4. Automated check: `tests/end-to-end/api-scenarios/persistence_check.py prepare` → restart → `… verify` (see TEST_REPORT.md).

## 4. Useful extras
- **Notification delivery inbox** (Simulator): every simulated SMS / WhatsApp / e-mail / push message with masked recipient.
- **Provider behaviours** (Simulator): make an insurer reject, delay, or fail temporarily/permanently and observe retries,
  dead-letters and operations alerts.
- **Governance reports**: CSV (cases, SLA, GOP, exceptional, audit) and PDF summary.
- **Reset**: `scripts/reset-demo.ps1` / `./scripts/reset-demo.sh` (demo mode only) restores the initial scenarios.
- **Arabic / English**: language switch in every application; the citizen app starts in Arabic (RTL).

## 5. Where to look in the code
See [README.md](README.md) and [docs/architecture/ARCHITECTURE.md](docs/architecture/ARCHITECTURE.md). Test evidence:
[TEST_REPORT.md](TEST_REPORT.md). Limitations: [docs/evaluation/KNOWN_LIMITATIONS.md](docs/evaluation/KNOWN_LIMITATIONS.md).
