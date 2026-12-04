# Arabic screenshots for presentations

```
scripts/make-screenshots.ps1        # Windows
./scripts/make-screenshots.sh       # Git Bash / Linux / macOS
```
The script needs the local stack running and takes about 6 minutes. It drives one realistic case through its whole life, so
every screen shows meaningful synthetic data. It writes `release/screenshots/<brand>-screenshots-ar/` and the same content as
a `.zip`, ready to send:

| Folder / file | Content |
|---|---|
| `mobile/` | Citizen app in Arabic, 1170×2532 (phone at 3×): language, onboarding, Nafath, home, insurance card, SOS, case progress, chat, closure, my cases, notifications, embassy, crash detection, offline SOS |
| `mobile-framed/` | The same in a phone frame on a transparent background, ready for slides |
| `portal/` | Portals in Arabic, 2880×1800 (2×), covering every workspace: operations, case workspace tabs, evacuation, insurer, embassy, governance, simulator, administration |
| `portal-framed/` | The same in a browser-window frame on a transparent background |
| `overview-mobile.png`, `overview-portal.png` | Contact sheets with the Arabic titles |
| `captions.csv` | Arabic and English title of every screenshot (UTF-8, opens in Excel) |
| `README.txt` | Bilingual note on the contents and the demonstration status |

| File | Role |
|---|---|
| `capture-ar.mjs` | Playwright: both apps in Arabic; the partner steps (insurer, hospital, guarantee of payment) run through the API |
| `frame.mjs` | Phone and window frames, overview sheets (Chromium, IBM Plex Arabic) |
| `package.py` | Folder layout, `captions.csv`, `README.txt`, zip |

The sign-in pages hide the demo password while capturing, and the demo data is reset before and after. Shared helpers
come from `tools/demo-video/lib.mjs`.
