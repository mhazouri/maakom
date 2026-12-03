# Security & Privacy Architecture

> Scope: a local **demonstration** with synthetic data. The controls below are implemented and tested where stated; production
> deployment requires the additional measures in §8 and an independent security assessment. No regulatory compliance,
> certification or production readiness is claimed.

## 1. Threat model (summary)

| Asset | Threats | Main controls |
|---|---|---|
| Emergency cases & medical data | IDOR across citizens/insurers/embassies, data leakage to partners | Resource-scoped queries (`CaseAccessPolicy`), 404 for out-of-scope ids, visibility levels, medical-document restrictions |
| Identities & sessions | credential stuffing, token theft, CSRF | OIDC code+PKCE, lockout (5 attempts/5 min), rate limits, bearer-only APIs, path-scoped HttpOnly cookie, short access tokens |
| Integrations | forged/replayed webhooks, duplicate delivery | HMAC-SHA256 signatures with timestamp window, inbox deduplication, API key to simulator, idempotency keys |
| Documents | malware upload, path traversal, oversized files, public links | MIME allow-list + magic-number sniffing, size limit, filename sanitisation, private object storage, authorised download only |
| Availability | flooding SOS/login | rate limiting (global, auth, webhook policies), idempotent SOS, async outbox |
| Audit integrity | repudiation | business audit trail with actor/roles/IP/correlation id, denied attempts recorded, ABP request audit log |

## 2. Identity, authentication, sessions

- OpenIddict OpenID Connect server; public clients use authorization code + **PKCE (S256)**; refresh tokens; 60-minute access tokens.
- Signing/encryption keys: RSA-2048 certificates generated once per environment, stored on the `apikeys` volume, protected by a
  passphrase from `.env` (`MAAKOM_CERT_PASSPHRASE`). Data-protection keys persisted in Redis.
- Passwords hashed by ASP.NET Core Identity (PBKDF2); minimum length 10 + complexity; lockout after 5 failures.
- Identity-provider abstraction (`IIdentityVerificationProvider`) for a future Nafath integration (simulated flow in the demo).
- APIs and SignalR accept **bearer tokens only** (authentication policy scheme). The interactive cookie (`maakom.auth`) is HttpOnly,
  SameSite=Lax and scoped to `/connect`; it never authenticates API calls → no CSRF surface. Razor login form uses antiforgery tokens.
- The password-grant client `Maakom_E2E` exists only in demo/testing mode for automated tests.

## 3. Authorisation

Two layers on every request (see [PERMISSIONS_MATRIX.md](PERMISSIONS_MATRIX.md) and ADR-0007):
1. **Permission** (ABP permission system, least-privilege role matrix seeded from code).
2. **Resource scope** – `ActorScope` is built server-side from the database: organisation membership, insurer, embassy jurisdictions,
   citizen profile, explicit family-follow grants. Case lists are filtered in SQL; single resources outside the scope return 404.
   Segregation of duties: exceptional coverage cannot be approved by its requester; clinical clearance only by MedicalReviewer.
Negative tests: `backend/test/Maakom.IntegrationTests` (isolation, GOP, exceptional, medical documents) and scenario S9.

## 4. Data protection & privacy by design (Saudi PDPL considerations)

| Principle | Implementation |
|---|---|
| Data minimisation | Location is attached only to an emergency request by default (`OnEmergencyOnly`); continuous tracking is never collected; `DuringActiveCase` is explicit opt-in; `Never` disables GPS. Retention worker removes coordinates from cases closed > N days (configurable). |
| Consent & revocation | Location sharing, crash detection and family follow permissions are explicit, timestamped and revocable in the citizen app. |
| Purpose limitation & need-to-know | Visibility levels; partners see masked national IDs; embassies get no medical documents or GOP financials. |
| Transparency | Citizen sees the complete citizen-visible timeline of their case. |
| Security of processing | Encryption in transit (TLS at proxy – production), private object storage, secrets via environment, audit trail. |
| Cross-border transfer | Insurer/assistance/hospital partners abroad receive only what is needed for the referral (reference, country, category, priority, summary); a production deployment needs PDPL cross-border transfer assessment, contractual clauses and SDAIA/NDMO guidance review. |
| Retention | Configurable settings (`Maakom.Retention.*`); demo values are illustrative and require legal approval. |
| Synthetic data | All demo identities, organisations and contacts are fictional; no real phone numbers are messaged (gateways are simulated and receive masked recipients). |

Healthcare & cybersecurity references to assess in production: PDPL and its implementing regulations, NCA Essential Cybersecurity
Controls (ECC) and Cloud Cybersecurity Controls (CCC), Ministry of Health / SeHE health-information policies, data-classification
and hosting requirements for government data (in-Kingdom hosting).

## 5. Logging & redaction

- Serilog structured JSON with correlation ids; `SensitiveDataDestructuringPolicy` masks national IDs, phone numbers, e-mail,
  coordinates, medical text, passport numbers, message bodies and credentials when objects are logged.
- The application never logs request bodies; the business audit trail stores redacted details (e.g. masked national ID).
- ABP auditing: GET requests and entity histories are not recorded (to avoid copying personal data into audit logs); actions are
  audited explicitly.

## 6. Application security controls

- Input validation via DTO data annotations (+ ABP validation → 400), domain invariants (coordinates, currency, amounts).
- EF Core parameterised queries; the only raw SQL uses whitelisted constant identifiers (sequences, demo truncate).
- XSS: Angular/Flutter escape output; server pages use Razor encoding; CSP on server-rendered pages; `X-Content-Type-Options`,
  `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy` headers.
- CSV export neutralises formula injection.
- Rate limiting: global 1 200 req/min per user/IP; sign-in 60/min per IP; webhooks 600/min per IP.
- File uploads: allow-list (PDF, JPEG, PNG, WEBP, HEIC, WEBM/OGG/MP4/AAC/MP3/WAV), magic-number check, 10 MB default limit,
  sanitised names, server-generated storage keys, downloads re-authorised and audited (denials audited too).

## 7. Secrets management

`.env` (git-ignored) generated by `scripts/setup` with random values; compose passes them as environment variables. No secret is
stored in source code. Compose contains clearly-labelled fallback values **for local demonstration only** so the stack can start
without setup; production must inject secrets from a vault (e.g. HashiCorp Vault / cloud KMS-backed secret store).

## 8. Production requirements (not part of the demo)

- TLS 1.2+ everywhere (public edge with HSTS; internal mTLS between services), `AuthServer:RequireHttps=true`, secure cookies.
- Keys in an HSM/KMS (token signing, data protection, database encryption keys); key rotation procedures.
- Network isolation: DMZ for the edge, private subnets for API/workers, database and object storage not routable from the internet;
  WAF + DDoS protection; egress allow-lists for partner integrations; private connectivity (VPN/private links) to government and insurers.
- Database: encryption at rest, PITR backups, encrypted off-site copies, regular restore tests; object storage versioning + encryption.
- Disaster recovery: documented RPO/RTO for an emergency service (proposal: RPO ≤ 5 min, RTO ≤ 30 min), secondary in-Kingdom site.
- Monitoring: SIEM integration, alerting on auth anomalies, integration failures, SLA breaches; vulnerability management and
  penetration testing; secure SDLC (SAST/DAST/dependency scanning).
- Formal DPIA, PDPL compliance review, NCA ECC assessment, contractual data-processing agreements with insurers and providers.
