# ADR-0009 – Local evaluation deployment

**Status:** Accepted

## Decision
Docker Compose with health-checked dependencies: postgres → migrator (completes) → api (healthy) → worker; nginx exposes one origin
(`http://localhost:8080`) for every app so OIDC redirect URIs, CORS and WebSockets need no per-machine configuration. Flutter and
Android tooling run inside `instrumentisto/flutter:3.41.6-androidsdk36-r0`, so evaluators need only Docker. Secrets are generated
into `.env` by `scripts/setup`; compose falls back to clearly-labelled demo values so `docker compose up --build -d` also works.

## Consequences
− Single instance of each service; **not** a high-availability deployment (see PRODUCTION_ROADMAP.md).
