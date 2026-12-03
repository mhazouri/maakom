# ADR-0005 – Authentication

**Status:** Accepted

## Decision
OpenIddict (via ABP) as the OpenID Connect server: authorization code + PKCE for the public portal, citizen and Swagger clients;
refresh tokens; persistent RSA signing/encryption certificates generated on first start into a volume (passphrase from env).
A branded bilingual sign-in page (`/Account/Login`) offers username/password and a **simulated Nafath-style** national-identity flow
behind `IIdentityVerificationProvider`. APIs and the SignalR hub authenticate with bearer tokens only (policy scheme); the sign-in
cookie is path-scoped to `/connect`, so it can never authenticate an API call (no CSRF exposure). A confidential password-grant
client exists only in demo/testing for automated tests.

## Consequences
+ Real standards-based login for every app; future Nafath integration plugs in behind the provider interface.
− The demonstration runs on HTTP (`AuthServer:RequireHttps=false`); production must terminate TLS and enable HTTPS-only cookies.
