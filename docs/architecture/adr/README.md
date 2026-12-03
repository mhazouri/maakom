# Architecture Decision Records

| ADR | Decision | Status |
|---|---|---|
| [0001](ADR-0001-platform-stack.md) | .NET 10 LTS + ABP 10.7.1 open-source modules (not ABP 11 / .NET 11) | Accepted |
| [0002](ADR-0002-modular-monolith.md) | Modular monolith with logical modules inside ABP layers | Accepted |
| [0003](ADR-0003-separate-state-machines.md) | Six coordinated state machines instead of one case status | Accepted |
| [0004](ADR-0004-outbox-inbox.md) | Own transactional outbox/inbox tables + background workers | Accepted |
| [0005](ADR-0005-authentication.md) | OpenIddict with a branded server-side login page; bearer-only APIs | Accepted |
| [0006](ADR-0006-simulated-integrations.md) | Separate mock-services container + signed webhooks for every external system | Accepted |
| [0007](ADR-0007-resource-authorization.md) | Central resource-level access policy; out-of-scope = 404 | Accepted |
| [0008](ADR-0008-frontends.md) | Angular portal (no commercial UI kit) + Flutter app incl. Flutter Web | Accepted |
| [0009](ADR-0009-deployment.md) | Docker Compose single-origin deployment; Flutter built in Docker | Accepted |
| [0010](ADR-0010-pdf-generation.md) | PDFsharp (MIT) with embedded IBM Plex fonts for GOP/report PDFs | Accepted |
| [0011](ADR-0011-runtime-brand-switch.md) | One deployment setting (`MAAKOM_BRAND`) selects the visual brand of every app at runtime | Accepted |
