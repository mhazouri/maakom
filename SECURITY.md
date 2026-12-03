# Security Policy – MA'AKOM demonstration

MA'AKOM is an **evaluation prototype** running on synthetic data. It is not certified, not assessed for regulatory compliance
and not production ready. Do not deploy it with real personal data.

## Reporting a vulnerability

Report suspected vulnerabilities privately to the project owner (do not open public issues). Include reproduction steps,
affected component and impact. Please do not access data that is not yours, and do not degrade the demonstration environment.

## Implemented controls (summary)

- OpenID Connect (OpenIddict) with authorization code + PKCE; refresh tokens; account lockout; rate limiting.
- Bearer-only APIs; sign-in cookie scoped to `/connect` (no CSRF exposure); antiforgery on the sign-in form.
- Role permissions (least privilege) **plus** resource-level scope checks (citizen ownership, insurer, assistance provider,
  embassy jurisdiction); out-of-scope resources return 404 – verified by automated negative tests.
- Medical documents restricted; protected downloads; upload type sniffing, size limits, filename sanitisation.
- Signed (HMAC-SHA256) and replay-protected webhooks with inbox deduplication.
- Business audit trail (actor, roles, IP, correlation id, reason); denied document downloads audited.
- Structured logs with sensitive-data redaction; secrets only via environment (`.env`, git-ignored).
- Location privacy: no continuous tracking; explicit, revocable consents; retention worker for coordinates.

Details: [docs/security/SECURITY_ARCHITECTURE.md](docs/security/SECURITY_ARCHITECTURE.md),
[docs/security/PERMISSIONS_MATRIX.md](docs/security/PERMISSIONS_MATRIX.md).

## Known limitations

The local deployment uses HTTP on localhost, single instances, self-signed token-signing keys on a Docker volume and demo
fallback secrets when `.env` is absent. See [docs/evaluation/KNOWN_LIMITATIONS.md](docs/evaluation/KNOWN_LIMITATIONS.md) and the
production requirements in the security architecture document.
