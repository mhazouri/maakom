# ADR-0011 – Runtime brand switch (MA'AKUM / classic)

**Status:** Accepted

## Context
A new visual identity ("MA'AKUM": Midnight / Horizon / Beacon / Sand / Mist palette, arc-and-dot logo) must replace the original one. The original identity must stay available, and it must be possible to switch back by configuration.

## Decision
- **One setting.** `Maakom:Brand` (`MAAKOM_BRAND`, values `maakum` | `classic`, default `maakum`) selects the brand of the whole deployment. The API publishes it anonymously at `GET /api/app/branding`.
- **Server-rendered pages and PDFs** use it directly.
- **Portal.** It fetches the brand before Angular bootstraps and sets `<html data-brand>`. CSS custom properties override the classic tokens. The `BRAND` injection token feeds the logo, the names, the chart and map palettes, and the tab titles.
- **Citizen app.** It resolves the brand before `runApp`: API first, then the brand remembered on the device, then the compile-time default. `Brand.*` colours are `const` `Color` subclasses that delegate to the active palette, the technique of Flutter's own `CupertinoDynamicColor`. The ~150 `const` widget sites therefore needed no rewrite. Start-up waits at most 0.8 s (3 s on first start), because a slow network must never delay the SOS screen.
- **Launcher, PWA icons and web manifest** are build-time assets. They are selected with a build argument, or with `scripts/build-apk --brand`.

## Consequences
+ The switch needs only an API restart and a browser reload. No rebuild is needed, except for launcher icons.
+ Both brands stay tested. The Playwright brand spec derives its expectations from the API, so it runs unchanged against either brand.
− Each client keeps its own copy of the palettes: Razor CSS, SCSS and Dart. `docs/product/BRANDING.md` lists every location.
− Seeded demo data and server-side texts stored in the database keep the "MA'AKOM" spelling. Examples are content articles, notification templates and organisation names.
