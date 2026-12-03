# Branding – MA'AKUM (default) and classic

The demonstration ships two visual brands. One deployment setting selects the brand of **every** surface:
- the sign-in and evaluation pages;
- the administrative portal;
- the citizen app (web, Android, iOS);
- the generated PDF documents.

| Brand id | Name | Look |
|---|---|---|
| `maakum` (default) | **MA'AKUM** · معكم | Midnight / Horizon / Beacon / Sand / Mist palette, arc-and-dot logo |
| `classic` | **MA'AKOM** · معكم | Original deep-green palette, "م" monogram tile |

The Arabic name (معكم) and the tagline ("معك أينما كنت" / "With you, wherever you are.") are the same in both brands.
The code, repository and documentation keep the project name MA'AKOM.

## Switching brand

```
# .env
MAAKOM_BRAND=classic          # or maakum
```
```
docker compose up -d api worker   # re-creates the API with the new value
```
Then reload the browser. The API publishes the brand at `GET /api/app/branding` (anonymous). The portal and the
citizen app read it before they render. Server pages and PDFs use it directly.

| Surface | How it follows the switch |
|---|---|
| Sign-in page, landing page, favicon | Rendered by the API: immediate |
| GOP / governance PDFs | Rendered by the API on each request. GOP PDFs that were already generated keep the brand they were made in. |
| Portal (`/portal`) | Reads the brand before Angular starts, then sets `<html data-brand>`, the favicon, the theme colour and the tab titles. The last brand is cached in `localStorage` (`maakom.brand`). |
| Citizen app (web / mobile) | Reads the brand before `runApp` and remembers it (`shared_preferences` key `maakom.brand`). Start-up never waits long, because this is an emergency app: it waits at most 0.8 s when a brand is remembered and 3 s on first start. A late answer is stored and applies at the next start. |
| Launcher icon (APK / iOS), PWA icons, web manifest | Fixed at build time. Rebuild the citizen image with `docker compose build citizen` (it takes `MAAKOM_BRAND` as a build argument) or build the APK with `scripts/build-apk.(sh\|ps1) [API] [brand]`. The checked-in icons are the `maakum` set. |

An unknown value falls back to `maakum` and is logged as a warning at API start-up. The active brand is logged as `Active brand: …`.

## MA'AKUM brand sheet

| Colour | Hex | Role |
|---|---|---|
| Midnight | `#0E1B3D` | Trust, depth: structure, headers, sidebar, text ink, logo arc |
| Horizon | `#2F6BFF` | Action, motion: accents, focus, active states, chart hue, logo dot |
| Beacon | `#FF5A4E` | **SOS only**: the SOS button, critical markers, logo dot on dark backgrounds |
| Sand | `#F7F1E8` | Warmth, paper: page background |
| Mist | `#E8EEF9` | Surfaces, cards: tinted panels, table headers, chips |
| White | `#FFFFFF` | Cards and inputs |

Brand-sheet proportion, in use: Midnight ≫ White > Horizon > Mist > Beacon.

### Accessibility steps (derived, WCAG 2.2 AA)
The brand colours are kept exact wherever they carry no small text. Where text sits on or in a brand colour, a contrast-checked step is used:

| Use | Value | Why |
|---|---|---|
| Filled-button fill (white label) | portal: gradient `#2F6BFF → #2457E0`; app and sign-in page: `#2B63F2` | White on `#2F6BFF` is 4.499:1, just under 4.5:1 |
| Link / accent text | `#1F55D6` (portal, sign-in page); `#2B63F2` (app) | ≥ 4.5:1 on White and on Sand |
| Critical / destructive text and buttons | `#C8302A` (app), `#D2362C` (portal, PDF) | Beacon as text is 3.1:1 |
| Text on the Beacon SOS button | Midnight `#0E1B3D` (5.5:1) | White on Beacon is 3.1:1 |
| Muted text | `#4F5B78` | 6.0:1 on Sand |

### Logo
The mark is an arc open to the right, with a dot at its centre. Geometry in a 100×100 box:
- **Arc:** radius 34 around (61, 50), stroke 11, round caps, 220° from 70° clockwise through the left.
- **Dot:** radius 13.

| Variant | Arc / dot | Use |
|---|---|---|
| Primary (`mark.svg`) | Midnight / Horizon | Light surfaces: sign-in card, app headers, welcome page |
| Reversed (`mark-reversed.svg`) | White / Beacon | Midnight surfaces: portal sidebar, landing hero, app splash, insurance card, PDF header band |
| Beacon (`mark-beacon.svg`) | Midnight / White on Beacon | Reserved for SOS material |
| App icon / favicon (`favicon.svg`, PNGs) | Reversed mark on a Midnight rounded tile | Launcher icons, PWA, browser tab |
| Lock-up (`lockup.svg`) | Mark, then "معكم", then spaced "MA'AKUM" | Documents and presentations |

### Charts (portal)
- **Single hue:** Horizon `#2F6BFF`; hover Midnight.
- **Categorical order:** `#2F6BFF`, `#C76E1A`, `#11917A`. Validated for lightness band, chroma, colour-vision-deficiency separation (worst adjacent ΔE 11) and ≥ 3:1 on white.
- **Map severity:** critical = Beacon, high = amber `#C48520`, normal = Horizon, resolved = `#7A8399`.
- Beacon never appears as a series colour.

## Where the brand lives

| Place | Contents |
|---|---|
| `branding/` | Source kit: SVG marks, lock-up, favicons, `render_icons.py` (renders the PNG icon sets from the mark geometry, Pillow only) |
| `backend/src/Maakom.Domain.Shared/Branding/MaakomBrands.cs` | Brand ids, names, anchor colours (pages, PDFs) |
| `backend/.../Branding/BrandingAppService.cs` | `GET /api/app/branding` |
| `backend/.../Pages/BrandHtml.cs`, `wwwroot/css/maakom-pages.css`, `wwwroot/branding/` | Server pages: `html[data-brand]` tokens, logo markup, favicons |
| `backend/.../Documents/PdfSupport.cs` | PDF header band, wordmark, colours |
| `web/maakom_portal/src/app/core/brand/` | Portal: brand definitions, loader, title strategy |
| `web/maakom_portal/src/styles/_variables.scss` | Portal tokens: classic on `:root`, MA'AKUM on `:root[data-brand='maakum']` |
| `mobile/maakom_flutter/lib/theme/app_theme.dart` | App palettes; `Brand.*` are `const` colours that resolve against the active brand |
| `mobile/maakom_flutter/lib/config/brand_loader.dart` | App: API, then remembered brand, then compile-time default |
| `mobile/maakom_flutter/branding/{maakum,classic}/`, `tool/apply_brand.sh` | Launcher / PWA icon sets and web manifests per brand |

## Adding a brand
1. **Backend.** Add a `BrandProfile` to `MaakomBrands`.
2. **Server pages.** Add an `html[data-brand="<id>"]` block to `maakom-pages.css`, and a logo branch in `BrandHtml`.
3. **Portal.** Add an entry to `BRANDS` in `brand.ts` and a `:root[data-brand='<id>']` block to `_variables.scss`.
4. **Citizen app.** Add a value to `BrandId` and a palette to `BrandProfile`. The unit test requires every colour role to be defined.
5. **Icons.** Add icon sets under `mobile/maakom_flutter/branding/<id>/`.
6. **Verify.** Run the suites, including `tests/end-to-end/playwright/tests/brand.spec.ts` with the new brand active.
