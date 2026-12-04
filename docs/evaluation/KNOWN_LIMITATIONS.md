# Known Limitations

Separated into (A) deliberate scope/assumptions of the demonstration and (B) implementation gaps/defects.

## A. Scope, assumptions and simulations (by design)
1. **Synthetic & fictional data only.** Citizens, insurers, hospitals, assistance and evacuation providers are fictional; embassy
   records use real city names but placeholder contact details.
2. **No real integrations.** Border control, Nafath-style identity, insurers, hospitals, evacuation providers and messaging
   gateways are simulated by `mock-services`. No SMS/WhatsApp/e-mail/push is ever sent; gateways only receive masked recipients.
3. **Policy terms are illustrative.** Benefits, limits, exclusions, SLA targets, allocation shares, exchange rates and the
   exceptional-coverage funding model are configuration values, not approved policy.
4. **GOP PDFs are demonstrations** watermarked "DEMO – NOT A VALID FINANCIAL GUARANTEE".
5. **Crash detection is simulated only** (see [CRASH_DETECTION.md](CRASH_DETECTION.md)); no device detects crashes in this build.
6. **No payments** (optional extra insurance is a "future feature" screen).
7. **Clinical decisions** are recorded from named clinicians by a MedicalReviewer; the platform never decides fitness to fly.
8. **Coverage geocoding** for SOS without a country uses the nearest seeded country centroid (no external reverse geocoder).

## B. Technical limitations of the evaluation build
1. **Not highly available**: single instance of each container on one host. Locally the stack uses plain HTTP; the
   internet-facing mode adds a single TLS front (Caddy, [PUBLIC_DEPLOYMENT.md](PUBLIC_DEPLOYMENT.md)) but no WAF, DDoS
   protection or redundancy. See [PRODUCTION_ROADMAP.md](PRODUCTION_ROADMAP.md).
2. **PDFs are English-only** (PDFsharp has no Arabic shaping); Arabic is fully supported in the UI and notifications.
3. **Dashboards aggregate in the application** from the filtered case set – adequate for demo volumes; production would use
   read models/materialised views.
4. **Outbox dispatch uses a single active worker** (distributed lock); horizontal partitioning is a roadmap item.
5. **Mock-services state is in memory** (behaviours, simulated identity transactions, gateway inbox); restarting it resets
   simulator behaviours to defaults. Platform data is unaffected (persisted in PostgreSQL/MinIO).
6. **Blob files are not deleted by the demo reset** (orphaned objects remain in MinIO; harmless).
7. **Seeded historical cases** use simplified coverage linkage (some closed cases predate the citizen's current trip).
8. **Leaflet map tiles** (if shown) require internet access to OpenStreetMap; the portal degrades to lists offline.
9. **Browser limitations of the citizen web app**: GPS needs a secure context (localhost or HTTPS); audio recording formats depend
   on the browser (WebM/Opus); no web push notifications; offline queue uses browser storage.
10. **iOS binary not built** (requires macOS/Xcode and Apple signing); iOS configuration is provided.
11. **Android APK is debug-signed** and has the API address compiled in. The default is `http://10.0.2.2:8080`, the emulator's alias
    for the host, and it does not work on a phone. A physical device needs a rebuild with the computer's LAN address:
    `scripts/build-apk.sh http://<LAN-IP>:8080` (see [MOBILE_BUILD_GUIDE.md](MOBILE_BUILD_GUIDE.md)). That build also allows plain HTTP to that address.
12. **No push notifications** on any platform (FCM/APNs/web push are not configured): alerts arrive in real time while the
    app is open (SignalR) and in the notifications inbox.
13. **Citizen web address bar**: screens opened programmatically (e.g. the case opened after an SOS is received) keep the
    previous URL; reloading the page returns to Home, where the active case is one tap away.
14. **Flutter Web renders to a canvas**: no browser find-in-page or text selection; assistive technologies use Flutter's
    accessibility tree, which the browser enables on demand.
15. **Plain HTTP outside localhost**: the portal's OIDC client requires HTTPS except on `localhost`. Opening the stack by IP or
    host name over HTTP requires `"requireHttps": false` in `web/maakom_portal/public/assets/config.json` and the origin in
    `MAAKOM_EXTRA_ORIGINS`; browsers also block GPS/microphone on non-secure origins.
16. **Automated UI coverage is selective**: Playwright covers sign-in, role workspaces, the live inbox with acknowledge/assign,
    insurer isolation, governance reports, the simulator border flow and the citizen SOS/offline flows. Other screens (chat
    voice notes, evacuation tracking, embassy/evacuation/admin workspaces in the portal, crash countdown) are covered at API
    level by the scenarios and were otherwise checked only in exploratory runs – see the
    [traceability matrix](../product/TRACEABILITY_MATRIX.md).
17. **No formal accessibility (WCAG) audit, no automated licence scan and no penetration test** were performed.
18. **Brand switch scope** (`MAAKOM_BRAND`, [BRANDING.md](../product/BRANDING.md)):
    - **Stored data keeps the "MA'AKOM" spelling under either brand.** This covers seeded demo data and stored server texts: content articles, notification templates, organisation and policy names, and OpenID client display names.
    - **Some assets are fixed at build time.** Launcher/PWA icons, the web manifest and the Android launcher label change only when the citizen image or the APK is rebuilt.
    - **Old documents stay in the old brand.** GOP PDFs generated before a switch keep their original brand.
    - **The citizen app may lag by one start.** It waits at most 0.8 s for the API at start-up, so on a slow network a switch applies at the next start.
19. **Internet-facing evaluation** ([PUBLIC_DEPLOYMENT.md](PUBLIC_DEPLOYMENT.md)):
    - **One shared password.** Every demonstration account uses it, including the system administrator. Anyone the password is shared with can sign in as any account. The public pages do not show it (`MAAKOM_SHOW_DEMO_PASSWORD=false`).
    - **Demonstration features stay reachable.** API documentation, the simulator and the demo reset remain available (behind sign-in where they act).
    - **The quick-tunnel link is temporary.** It changes on every start and is down while the computer sleeps. The Android app must be rebuilt for each new link.
    - **Partly executed.** The server route was deployed and tested over the internet from one computer. The tunnel was not executed, and nothing was tested from the evaluators' networks or on a phone (TEST_REPORT section 4).
20. **MinIO image no longer downloadable.** MinIO stopped publishing public container images, so `quay.io/minio/minio` and
    `minio/minio` refuse anonymous pulls. A machine that does not have the image cannot start the stack until the image is
    copied from another machine (`docker save` / `docker load`, [PUBLIC_DEPLOYMENT.md](PUBLIC_DEPLOYMENT.md) step 4) or
    `MAAKOM_MINIO_IMAGE` points at a pullable S3-compatible image. Replacing MinIO with a maintained S3-compatible store
    (or the file-system blob provider the API already supports) is open work.
