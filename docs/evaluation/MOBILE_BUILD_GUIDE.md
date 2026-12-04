# Mobile Build Guide – MA'AKOM citizen app (Flutter)

The citizen app is one Flutter 3.41.6 / Dart 3.11.4 code base (`mobile/maakom_flutter`) for **Android**, **iOS** and
**Flutter Web**. No local Flutter installation is needed: every command below runs in the pinned Docker image
`instrumentisto/flutter:3.41.6-androidsdk36-r0` (Flutter + Android SDK 36).

> Demonstration build: synthetic data, simulated integrations, debug-signed. It must not be published to an app store.

| Target | Status in this delivery | How |
|---|---|---|
| Flutter Web | built and served by Docker Compose at `http://localhost:8080/citizen/`; exercised by Playwright | `docker compose up --build -d` |
| Android APK | built in the Flutter container (see [TEST_REPORT.md](../../TEST_REPORT.md) for the recorded result) | `scripts/build-apk.sh` / `scripts/build-apk.ps1` |
| iOS | **not built** (requires macOS + Xcode + Apple signing); project configuration provided | see section 4 |

## 1. Android APK

```bash
./scripts/build-apk.sh                              # Windows: powershell -File scripts/build-apk.ps1
./scripts/build-apk.sh http://192.168.1.20:8080     # API address compiled into the app (default http://10.0.2.2:8080)
./scripts/build-apk.sh http://10.0.2.2:8080 classic # launcher icon of the classic brand (default: MAAKOM_BRAND from .env)
```

- **Brand**: colours, logo and name inside the app follow the API's brand (`MAAKOM_BRAND`) at every start. The launcher
  icon and the first-start default are chosen at build time (second argument / `-Brand`). See [BRANDING.md](../product/BRANDING.md).

Output: `release/android/maakom-citizen-demo.apk` (git-ignored, regenerate at will).

A build downloads the Android NDK (≈1.2 GB) inside the throwaway build container – about 40 minutes on the reference
machine. Gradle and pub caches persist in the `maakom_gradle_cache` / `maakom_pub_cache` volumes; the NDK does not (it lives in
the container's SDK directory), so every build downloads it again. Persisting the SDK directory in a volume would avoid that
but has not been tested in this delivery.

- **API address** is compile-time (`--dart-define=MAAKOM_API=...`). The default `http://10.0.2.2:8080` is the Android
  emulator's alias for the host machine, i.e. the Docker stack's reverse proxy.
- **Signing**: the release build is signed with the Flutter debug key (`android/app/build.gradle.kts`). It installs on
  emulators and on devices with "install unknown apps" enabled; it is not suitable for distribution.
- **Identity**: `applicationId sa.maakom.demo.citizen`, label "معكم MA'AKOM" (launcher label not branded), minimum Android 7.0 (API 24).
- **Permissions**: INTERNET, ACCESS_NETWORK_STATE, ACCESS_FINE/COARSE_LOCATION, RECORD_AUDIO (all requested at the point
  of use, with an explanation; location defaults to "only when I send an emergency request").
- **Sign-in**: authorization code + PKCE in the system browser; the redirect `sa.maakom.demo://callback` is registered on
  the `Maakom_Citizen` client by the API seeder and captured by `flutter_web_auth_2`.
- **Plain HTTP** is allowed only for `10.0.2.2`, `10.0.3.2`, `localhost` and `127.0.0.1`
  (`android/app/src/main/res/xml/network_security_config.xml`). Everything else requires HTTPS.

### Install and run on an emulator

1. Start the stack (`scripts/start`) and an Android emulator (Android Studio → Device Manager).
2. `adb install -r release/android/maakom-citizen-demo.apk`
3. Open "معكم MA'AKOM" → choose the language → onboarding → **Sign in** → server sign-in page → e.g. national ID
   `1000000002` → *Verify identity* → *Approve in simulated Nafath app* (or username `citizen.france` + demo password).

### Physical device on the same network

The default APK uses `http://10.0.2.2:8080`. That address exists only inside the Android **emulator**: on a phone, sign-in
fails because the app cannot reach it. Build the APK with the computer's LAN address instead:

1. **Find the computer's IPv4 address on the Wi-Fi/LAN.**
   - Windows: run `ipconfig`, then read the Wi-Fi adapter's "IPv4 Address".
   - macOS/Linux: run `ip addr` or `ifconfig`.
   - Example: `192.168.100.85`.
2. **Check that the phone can reach the computer.** Connect the phone to the same Wi-Fi, then open
   `http://<IP>:8080/health/live` in the phone's browser. It must show `Healthy`.
   - If it does not, allow inbound TCP 8080 in the computer's firewall. Docker Desktop normally adds an "allow" rule for its backend.
   - Some guest or office Wi-Fi networks isolate clients from each other.
3. **Build the APK:**
   ```bash
   ./scripts/build-apk.sh http://<IP>:8080          # Windows: powershell -File scripts/build-apk.ps1 -ApiUrl http://<IP>:8080
   ```
   For this build only, the script also allows plain HTTP to `<IP>` (`tool/allow_cleartext_host.sh`). Android otherwise
   blocks HTTP to anything but the emulator/localhost addresses. The checked-in file is restored afterwards.
4. **Install** `release/android/maakom-citizen-demo.apk`. Uninstall the previous build first if Android reports a conflict.
   Sign in with Nafath (for example national ID `1000000002`) or with `citizen.france` and the demo password.

Server side, nothing changes for the app. Its redirect `sa.maakom.demo://callback` does not depend on the address, and it
rebases the sign-in endpoints onto the address it was built with. `MAAKOM_EXTRA_ORIGINS=http://<IP>:8080` is needed only to
open the **web** apps (`/portal`, `/citizen`) from the phone's browser.

To check the server from the computer exactly as the phone will use it (login page, PKCE, mobile redirect, token, API call):
```bash
docker run --rm -v "$PWD/tests/end-to-end/api-scenarios:/s" -w /s -e MAAKOM_BASE_URL=http://<IP>:8080   -e MAAKOM_DEMO_PASSWORD=<demo password> python:3.13-alpine python pkce_flow_check.py citizen.france --mobile
```
If the computer's IP address changes (DHCP), rebuild the APK.

### Public HTTPS deployment (evaluators anywhere)

For a deployment reachable from the internet ([PUBLIC_DEPLOYMENT.md](PUBLIC_DEPLOYMENT.md)), build the APK with its public address:
```bash
./scripts/build-apk.sh https://maakom.example.org    # Windows: powershell -File scripts/build-apk.ps1 -ApiUrl https://maakom.example.org
```
The phone then needs only internet access, not the same Wi-Fi. No plain-HTTP exception is added for an `https://` address.
For a Cloudflare quick tunnel, the link changes on every start, so the APK must be rebuilt each time. Use a server for anything longer than a session.

## 2. Flutter Web

Built by `docker compose up --build -d` (service `citizen`, `mobile/maakom_flutter/Dockerfile`): release build with
`--base-href /citizen/ --no-web-resources-cdn` (no external CDN at runtime), served by unprivileged nginx on port 8080 behind
the reverse proxy. Runtime configuration is `config.json` next to `index.html` (`{"apiBaseUrl": "", "demoMode": true}`;
empty = same origin). Browser limitations (secure context for GPS/microphone, no web push, per-tab session) are listed in
`mobile/maakom_flutter/README.md` and [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md).

## 3. Tests

```bash
./scripts/test.sh --flutter      # flutter analyze + unit/widget tests + headless integration test (flutter-tester device)
./scripts/test.sh --e2e          # Playwright: citizen web against the running stack (sign-in, insurance card, SOS, offline SOS)
```

An emulator/device run of `integration_test/` (`flutter test integration_test`) needs a connected device and was not part
of the automated evidence in this delivery.

## 4. iOS (not built in this delivery)

On macOS with Xcode 16+ and Flutter 3.41.6:

```bash
cd mobile/maakom_flutter
flutter pub get
flutter run -d ios --dart-define=MAAKOM_API=http://localhost:8080         # simulator shares the Mac's localhost
flutter build ipa --dart-define=MAAKOM_API=https://<your-demo-host>        # device build; needs an Apple team
```

Bundle id `sa.maakom.demo.citizen`; set the signing team in Xcode (Runner → Signing & Capabilities). `Info.plist` already
declares the `sa.maakom.demo` URL scheme (OIDC callback), bilingual usage descriptions (location when in use, microphone,
camera, photo library), `CFBundleLocalizations` ar/en and `NSAllowsLocalNetworking` for the plain-HTTP demo API (remove for
production). Automatic crash detection with Apple SafetyKit additionally requires the managed entitlement
`com.apple.developer.severe-vehicular-crash-event`, which this demonstration does not have (see
[CRASH_DETECTION.md](CRASH_DETECTION.md)).

## 5. Troubleshooting

| Symptom | Cause / fix |
|---|---|
| `the working directory 'C:/Program Files/Git/app' is invalid` | Old script version under Git Bash; current `scripts/common.sh` disables MSYS path conversion for `docker` calls. Or use the `.ps1` script. |
| App shows "cannot reach the server" on the emulator | Stack not running, or the APK was built for another address; check `http://10.0.2.2:8080/health/live` in the emulator's browser. |
| Sign-in page opens but the app never returns | Redirect URI changed; it must be `sa.maakom.demo://callback` (server `OpenIddict:MobileRedirectUri`). |
| Location never captured on the web build | Page is not a secure context (use `http://localhost` or HTTPS); the SOS falls back to the manual location field. |
