# Product demonstration video

Generates a narrated-by-captions video of the real product. A scripted citizen (phone) and operations officer (portal)
use the running stack side by side, with bilingual captions. The result is meant for presentations: embed it in PowerPoint
with **Insert → Video → This Device**.

```
scripts/make-demo-video.ps1        # Windows
./scripts/make-demo-video.sh       # Git Bash / Linux / macOS
```
It needs the local stack running (`scripts/start.*`) and takes about 10 minutes. Output in `release/video/`:

| File | Content |
|---|---|
| `<brand>-product-demo.mp4` | Full video: title card, 19 captioned steps, closing card. 1920×1080, H.264, 30 fps, no audio, about 3.5 min |
| `chapters/01-citizen-app.mp4` … `06-offline-and-arabic.mp4` | The same steps as separate clips, one per slide |
| `<brand>-product-demo-poster.png` | Title card, usable as the video's poster frame |

## Short Arabic version (at most 90 seconds)

```
scripts/make-demo-video.ps1 -Variant ar     # Windows
./scripts/make-demo-video.sh --ar           # Git Bash / Linux / macOS
```
It writes `release/video/<brand>-product-demo-ar-90s.mp4` (about 85 s). Both apps run in Arabic (right to left), the
captions are Arabic only, and the layout is mirrored, with the phone on the right.

**Content: the essential actions only.**
1. Nafath sign-in.
2. SOS, then the live alert at the operations centre.
3. The officer opens the case, then acknowledges and assigns it (live on the phone).
4. The officer and the citizen exchange messages.
5. Insurer, hospital and guarantee of payment.
6. Closure.
7. The executive dashboard.
8. An offline SOS.

**How the length is controlled.** Each shot in `shots-ar.json` has a time budget in `seconds`; the recording is played faster to fit, never slower. The composer fails if the total exceeds `maxSeconds` (90). `"fade": 0` gives straight cuts with no fades, and each shot starts at the mark where the previous one ended, so the video plays as one continuous take. Files: `record-ar.mjs`, `shots-ar.json`. The renderer and composer are shared with the English version.

## The story
1. **Citizen app:** first start in English or Arabic, Nafath sign-in (simulated), coverage active.
2. **SOS:** life-threatening flag, type and GPS location. The live inbox raises a new-SOS alert in real time, and the officer opens the case (patient, map, service-level timers).
3. **Case handling:**
   - The officer acknowledges and assigns the case; the citizen's app shows each status as it changes.
   - The officer and the citizen exchange messages inside the case.
4. **Partners and closure:**
   - Coverage is verified, and the insurer acknowledges and accepts the referral.
   - The hospital accepts the patient and a guarantee of payment is issued.
   - The portal shows the timeline. Treatment and discharge follow, then the case is closed.
5. **Workspaces:** governance dashboard, evacuation board, insurer, embassy, and the integration simulator (a border event activates cover).
6. **Offline and Arabic:** an SOS made offline is sent when the connection returns; both apps switch to Arabic.

Partner systems (insurer, hospital) act through the API off camera; the cameras show their effect.

## How it works
| File | Role |
|---|---|
| `record.mjs` | Drives the apps with Playwright and records every repaint of each page (DevTools screencast, full quality) with its time. Writes the shot boundaries to `marks.json`. |
| `lib.mjs` | Capture, visible cursor and tap indicator, smooth clicks, Flutter helpers, API helpers |
| `shots.json` | Shot list: marks, speed, which portal fills the window, English and Arabic captions, chapters |
| `render-overlays.mjs` | Renders the background, the phone and window frames, the caption bars and the cards with Chromium. It uses IBM Plex fonts, and the brand name and colours from `GET /api/app/branding`, so the video follows `MAAKOM_BRAND`. |
| `compose.py` + `Dockerfile` | ffmpeg: one constant-frame-rate clip per capture, one segment per shot (framed, captioned, faded), then the video and the chapters |
| `explore.mjs` | Development aid: walks the story and saves screenshots plus the on-screen controls of each step |

To change the wording, edit `shots.json` (captions) or the card texts in `render-overlays.mjs`. Then re-run the script; you can also re-run only the last two steps on the existing recording. To add a step, add actions and `mark()` calls in `record.mjs` and a shot in `shots.json`.

All data shown is synthetic. The recording hides the demo password on the sign-in page and resets the demo data before and after.
