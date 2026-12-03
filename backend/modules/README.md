# Backend modules

MA'AKOM is a **modular monolith** (ADR-0002). The 19 business modules are implemented as namespaces that cut vertically through the
ABP layers in `backend/src` rather than as separate assemblies, which keeps transactions simple for the MVP while preserving clear
seams for later extraction. The module → code map is in [docs/architecture/ARCHITECTURE.md §3](../../docs/architecture/ARCHITECTURE.md).

| Layer project | Content per module |
|---|---|
| `Maakom.Domain.Shared` | enums, constants, localisation keys |
| `Maakom.Domain` | aggregates, state machines, domain services (`<Module>/`) |
| `Maakom.Application.Contracts` | DTOs, permissions (`<Module>/`) |
| `Maakom.Application` | application services, seeders, workers (`<Module>/`) |
| `Maakom.EntityFrameworkCore` | mappings, migrations |

Extraction recipe: move a module's folders into a dedicated ABP module (`Maakom.<Module>.Domain`, `.Application`, …), give it its own
DbContext/schema, and replace direct domain-service calls by outbox events consumed through the existing inbox mechanism.
External integrations live in [`../integrations`](../integrations).
