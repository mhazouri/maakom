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
1. **Not highly available**: single instance of each container on one host; local HTTP (TLS must be terminated at the proxy in
   production); see [PRODUCTION_ROADMAP.md](PRODUCTION_ROADMAP.md).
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

_Frontend-specific limitations are appended after the frontend builds are verified._
