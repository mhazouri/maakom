# MA'AKOM (معكم) – citizen app (Flutter)

Demonstration citizen application of a proposed national medical-emergency & evacuation platform for Saudi citizens
travelling abroad – **"معك أينما كنت" / "With you, wherever you are."**
Synthetic data only; not an operational service and not endorsed by any authority (a persistent banner says so).

Targets: **Android**, **iOS** and **Flutter Web** (served under `/citizen/`). Arabic is the default language (full RTL),
English is available at runtime.

## What is inside

| Area | Implementation |
|---|---|
| Onboarding | splash → language (Arabic default) → 3-step programme introduction (help abroad, coverage activates on departure – demonstration, SOS does **not** dispatch ambulances) → privacy & permissions (location `OnEmergencyOnly` default / `DuringActiveCase` opt-in / `Never`, notifications, microphone) → sign-in |
| Auth | OIDC authorization code + PKCE (S256), public client `Maakom_Citizen`, scopes `openid profile email roles offline_access Maakom`. Web: full-page redirect to `<origin>/citizen/`, verifier/state in `sessionStorage`, URL cleaned after the code exchange; access credential in memory, refresh credential + ID hint in `sessionStorage`. Mobile: `flutter_web_auth_2` (Custom Tabs / ASWebAuthenticationSession) with `sa.maakom.demo://callback`, credentials in `flutter_secure_storage`. Single-flight refresh, transparent 401 → refresh → retry, end-session on logout |
| Home | greeting, current trip, very prominent red SOS button, local emergency number (country reference data; **calls are never dialled** – a dialog explains this), embassy shortcut, active case card (live), digital insurance card, services grid, notifications badge, live-connection indicator |
| SOS (offline-first) | confirmation step with life-threatening toggle and "call local emergency services first – MA'AKOM does not dispatch ambulances", category chips, optional description, dependent, hospital, alternative phone, GPS (respecting the sharing preference) or manual location. Request is **persisted on the device before sending** (`shared_preferences`), retried with backoff (2/4/8/16/32/60 s) and on connectivity regain, app resume and app restart, always with the same `clientRequestId`; UI distinguishes *Saved on this device – NOT yet received*, *Sending…*, *Failed – will retry*, *Not accepted* and *Received by MA'AKOM – reference MAK-…* (only after the server response); local cancel; opens the case after acknowledgement |
| Case `/cases/:id` | reference, bilingual status, progress, priority, officer, insurer/referral, coverage decision, GOP, treatment, hospital/admission, evacuation, last update (relative + local + Riyadh time), bilingual timeline, chat/documents/evacuation/embassy links, citizen cancel (only when `allowedActions` contains `cancel`), family-follower read-only notice, SignalR live refresh, offline cache |
| Communication centre | `CitizenOperations` chat: text, voice notes (record → `send-media` Type=Voice; playback through an authorised download), photos, medical documents, timestamps, sent/delivered/read ticks, mark-as-read on view, idempotent `clientMessageId`, optimistic sending with tap-to-retry |
| Evacuation tracking | status, fit-to-fly decision and clearance text, provider, departure, receiving hospital, ETD/ETA and actual times, latest update, segments (mode icons, from→to with countries, scheduled/actual, reference), 14-milestone progress. Read-only (also for authorised family followers) |
| More | my cases (incl. followed family cases), insurance card (flip) + benefits/exclusions with the demonstration disclaimer, nearby hospitals (GPS → distance, phone, emergency dept., open in maps) or by country, embassy directory (placeholder contacts flagged), emergency numbers directory, awareness & FAQ, trips + optional trip registration, profile (contact, blood type, medical notes), family members CRUD incl. *can follow my cases*, emergency contacts CRUD, location-sharing preference (grant/revoke), crash-detection consent + `register-device` capability/limitations, notifications inbox, "Optional additional travel insurance – coming in a future phase, no payments" |
| Crash detection (simulated) | on SignalR `crashDetected` and on start/resume (`/crash-event/pending`): full-screen "Are you OK?" with countdown to `confirmationDeadline` → *I need help* (`confirm`, opens the case) or *I'm OK – cancel*. No accelerometer heuristics. Honest platform-limitations screen (iOS SafetyKit entitlement, no universal Android API, nothing on the web) |
| Real time | SignalR `/signalr-hubs/case` (WebSockets, `accessTokenFactory`), automatic reconnect + restart loop, re-sync after reconnect; events `caseChanged`, `messagePosted`, `messageStatus`, `notification` (toast + badge), `crashDetected`, `coverageChanged` |

Code map: `lib/core` (auth, http, models, realtime, sos queue, state, media, location), `lib/features/*` (screens),
`lib/l10n/strings.dart` (typed bilingual strings, both languages side by side), `lib/theme` (brand tokens),
`lib/widgets` (banner, state views, cards).

Brand tokens: two brands chosen at start-up from the API (`GET /api/app/branding`, `MAAKOM_BRAND`) – `maakum` (Midnight
`#0E1B3D`, Horizon `#2F6BFF`, Beacon `#FF5A4E` for the SOS button, Sand `#F7F1E8`, Mist `#E8EEF9`; arc-and-dot logo) and
`classic` (primary `#124B3C`, secondary `#17654F`, emergency `#C52F35`, background `#F5F7F6`); warning `#C48520` in both.
`Brand.*` are `const` colours resolving against the active brand (`lib/theme/app_theme.dart`); launcher/PWA icons per brand in
`branding/` (`sh tool/apply_brand.sh <brand>`); see `docs/product/BRANDING.md`;
fonts IBM Plex Sans Arabic + IBM Plex Sans bundled in `assets/fonts` (no CDN; the web build also self-hosts CanvasKit
via `--no-web-resources-cdn`).

## Tooling (Docker – Flutter is not required on the host)

All commands use the image `instrumentisto/flutter:3.41.6-androidsdk36-r0` (Flutter 3.41.6, Dart 3.11.4, Android SDK 36)
with named volumes for the pub and Gradle caches. From `mobile/maakom_flutter` (Git Bash on Windows: prefix with
`MSYS_NO_PATHCONV=1`):

```sh
# one long-lived dev container (fast repeated commands)
docker run -d --name maakom_flutter_dev -v "$PWD:/app" -v maakom_pub_cache:/root/.pub-cache \
  -v maakom_gradle_cache:/root/.gradle -w /app instrumentisto/flutter:3.41.6-androidsdk36-r0 sleep infinity

docker exec maakom_flutter_dev flutter pub get
docker exec maakom_flutter_dev flutter analyze
docker exec maakom_flutter_dev flutter test                                   # unit + widget tests
docker exec maakom_flutter_dev flutter test -d flutter-tester integration_test/sos_queue_flow_test.dart   # headless
docker exec maakom_flutter_dev flutter build web --release --base-href /citizen/ --no-web-resources-cdn
docker exec maakom_flutter_dev flutter build apk --release                    # debug-signed demo APK
```

`flutter test integration_test` (without `-d`) needs a connected device/emulator; in the container use the
`flutter-tester` device as shown above. On a machine with an emulator: `flutter test integration_test`.

Dependencies are pinned to exact versions in `pubspec.yaml`; `pubspec.lock` is committed.

## Configuration

| Platform | How |
|---|---|
| Web | `config.json` next to `index.html` (resolved against `<base href>`): `{ "apiBaseUrl": "", "demoMode": true }` – empty = same origin (Docker topology). For local dev point it at `http://localhost:5080`. |
| Android/iOS | compile-time `--dart-define=MAAKOM_API=http://10.0.2.2:8080` (default = Android emulator → host port 8080), optional `--dart-define=MAAKOM_DEMO=false`. |

OIDC endpoints are taken from the discovery document but always rebased on the configured API origin, so the app
works when it reaches the server through another host name (e.g. `10.0.2.2`).

## Running

### Web (local dev against the API on :5080)

```sh
sh tool/serve_web_local.sh            # builds, copies to serve/citizen, runs nginx on :5300 with config.json → http://localhost:5080
open http://localhost:5300/citizen/   # registered redirect URI: http://localhost:5300/citizen/
```

### Web in Docker (production-like)

```sh
docker build -t maakom/citizen-web:1.0.0 .
docker run --rm -p 8080:8080 maakom/citizen-web:1.0.0     # http://localhost:8080/citizen/  (same-origin API expected)
# override runtime config:  -v "$PWD/my-config.json:/usr/share/nginx/html/citizen/config.json:ro"
```

The image (`nginxinc/nginx-unprivileged:1.29-alpine`) serves the build under `/usr/share/nginx/html/citizen/` on port
8080 with SPA fallback to `/citizen/index.html`, `no-cache` for `index.html`, `config.json`, `flutter_bootstrap.js`
and `flutter_service_worker.js`, gzip and basic security headers (`nginx.conf`, `maakom-headers.inc`).

### Android emulator

```sh
flutter run --dart-define=MAAKOM_API=http://10.0.2.2:8080     # Docker stack on the host (port 8080)
flutter run --dart-define=MAAKOM_API=http://10.0.2.2:5080     # dev API on the host (port 5080)
```

Cleartext HTTP is permitted **only** for `10.0.2.2`, `10.0.3.2`, `localhost`, `127.0.0.1`
(`android/app/src/main/res/xml/network_security_config.xml`). The redirect `sa.maakom.demo://callback` is captured by
`flutter_web_auth_2`'s `CallbackActivity` (see `AndroidManifest.xml`). APK: `applicationId sa.maakom.demo.citizen`,
label "معكم MA'AKOM", permissions INTERNET, ACCESS_NETWORK_STATE, ACCESS_FINE/COARSE_LOCATION, RECORD_AUDIO.

### Physical device (LAN)

1. Run the API/stack on your computer and find its LAN IP (e.g. `192.168.1.20`).
2. Build with `--dart-define=MAAKOM_API=http://192.168.1.20:8080`.
3. Add `<domain includeSubdomains="false">192.168.1.20</domain>` to `network_security_config.xml` (Android) – iOS
   already allows local networking (`NSAllowsLocalNetworking`).
4. The server must accept that origin: add `http://192.168.1.20:8080` to `OpenIddict:ExtraOrigins` (redirect URIs for
   the web build) and CORS if you also open the web build from the phone. The mobile redirect
   `sa.maakom.demo://callback` is origin-independent. The API's `PublicBaseUrl`/issuer stays unchanged; the app does not
   validate the issuer host.

### iOS simulator & signing

Not buildable in this Linux container. On macOS with Xcode: `flutter run -d ios --dart-define=MAAKOM_API=http://localhost:8080`
(the simulator shares the Mac's localhost). Bundle id `sa.maakom.demo.citizen`; set your team in Xcode
(Runner → Signing & Capabilities) for a device build. `Info.plist` contains the URL scheme `sa.maakom.demo`
(OIDC callback), bilingual usage descriptions for location (when in use), microphone, camera and photo library,
`CFBundleLocalizations` ar/en and `NSAllowsLocalNetworking` for the plain-HTTP demo API (remove for production).
Crash detection via SafetyKit would require an Apple entitlement this demonstration does not have.

## Browser limitations

- **Geolocation** requires a secure context (HTTPS) – `http://localhost` is treated as secure, a LAN IP over HTTP is not
  (the SOS flow then falls back to the manual location field).
- **Voice notes** use `MediaRecorder`: Opus/WebM on Chrome/Edge/Firefox, AAC/MP4 on Safari, WAV as fallback; all are
  accepted by the server (content is sniffed). Microphone also requires a secure context.
- **Camera capture** is not offered on the web (gallery/file chooser only).
- **Offline**: the SOS outbox lives in `localStorage` and is retried while the tab is open, on reconnect and on the next
  visit; a closed tab cannot send anything. Tokens are kept per tab (`sessionStorage`), so a new tab signs in again.
- **Push notifications** are not supported on the web (nor configured on mobile) in this demo: alerts arrive in-app via
  SignalR and in the notifications inbox.
- Flutter Web renders to a canvas; screen-reader support uses Flutter's accessibility tree (enabled on demand by the
  browser's assistive technology).

## Tests

- `test/sos_queue_test.dart` – offline SOS outbox: persisted before send, backoff retries, forced retries, same
  `clientRequestId`, no concurrent sends, exactly-once completion, rejection handling, restart recovery, cancel, timer.
- `test/pkce_auth_test.dart` – PKCE (S256, verifier charset/length, serialisation), authorize URL, endpoint rebasing,
  refresh rotation / expiry / offline behaviour.
- `test/api_client_test.dart` – ABP/OAuth error parsing, transient classification, bearer/Accept-Language, 401 refresh +
  retry, 204, network errors, multipart `send-media`.
- `test/widgets_test.dart` – SOS button prominence and confirmation flow (fake backend), offline pending indicator
  states, insurance card states and flip, RTL/LTR rendering.
- `test/router_flow_test.dart` – first-run flow through the real router guards, deep-link preservation.
- `integration_test/sos_queue_flow_test.dart` – SOS outbox through the real HTTP client stack against a fake
  operations centre (offline → 504 → app restart → online, server-side dedupe).
- Browser end-to-end tests of the web build against the full stack live in `tests/end-to-end/playwright`
  (`citizen-web.spec.ts`: first run, simulated Nafath sign-in, insurance card, SOS, offline SOS recovery);
  run them with `./scripts/test.sh --e2e`.
