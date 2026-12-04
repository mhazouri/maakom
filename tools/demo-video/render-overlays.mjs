// Renders the still layers of the demo video with Chromium (real Arabic shaping, the product's IBM Plex fonts):
// background, device frames, one caption bar per shot, title and closing cards. Brand name and colours come from the
// running platform (GET /api/app/branding), so the video follows MAAKOM_BRAND. Output: OUT/overlays/*.png + layout.json.
// SHOTS=shots-ar.json VIDEO_LANG=ar renders the Arabic version: Arabic-only text, mirrored layout (phone on the right).
import { chromium } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { BASE, OUT } from './lib.mjs';

const dir = path.join(OUT, 'overlays');
fs.mkdirSync(dir, { recursive: true });
const shots = JSON.parse(fs.readFileSync(new URL(`./${process.env.SHOTS ?? 'shots.json'}`, import.meta.url), 'utf8'));
const AR = (process.env.VIDEO_LANG ?? shots.lang ?? 'en') === 'ar';
const digits = (n) => (AR ? String(n).replace(/\d/g, (d) => '٠١٢٣٤٥٦٧٨٩'[d]) : String(n));
const brand = await (await fetch(`${BASE}/api/app/branding`)).json();

const PALETTES = {
  maakum: { bg1: '#0E1B3D', bg2: '#1A3170', glow: 'rgba(47,107,255,.28)', accent: '#2F6BFF', accentText: '#FFFFFF', muted: 'rgba(232,238,249,.74)', panel: 'rgba(255,255,255,.07)', line: 'rgba(232,238,249,.16)', dot: '#FF5A4E' },
  classic: { bg1: '#0B2E25', bg2: '#17654F', glow: 'rgba(23,101,79,.35)', accent: '#17654F', accentText: '#FFFFFF', muted: 'rgba(232,239,236,.76)', panel: 'rgba(255,255,255,.07)', line: 'rgba(232,239,236,.16)', dot: '#C52F35' }
};
const P = PALETTES[brand.brand] ?? PALETTES.maakum;
const markSvg = brand.brand === 'maakum'
  ? fs.readFileSync('/branding/maakum/mark-reversed.svg', 'utf8').replace(/<\?xml[^>]*>/, '')
  : `<svg viewBox="0 0 100 100"><rect width="100" height="100" rx="22" fill="${P.accent}"/><text x="50" y="68" font-size="58" text-anchor="middle" fill="#fff" font-family="PlexAr">م</text></svg>`;

// Layout (pixels of the 1920×1080 video). compose.py places the recordings exactly here.
const L = {
  phone: { x: AR ? 1920 - 96 - 390 : 96, y: 96, w: 390, h: 844, bezel: 14, radius: 42 },
  window: { x: AR ? 1920 - 572 - 1296 : 572, y: 124, w: 1296, h: 810, bar: 38, radius: 14 },
  caption: { x: 82, y: 966, w: 1786, h: 100 },
  brand: brand.brand,
  fadeColor: P.bg1
};
fs.writeFileSync(path.join(dir, 'layout.json'), JSON.stringify(L, null, 2));

const css = `
@font-face{font-family:Plex;src:url(file:///fonts/IBMPlexSans-Regular.ttf);font-weight:400}
@font-face{font-family:Plex;src:url(file:///fonts/IBMPlexSans-SemiBold.ttf);font-weight:600}
@font-face{font-family:Plex;src:url(file:///fonts/IBMPlexSans-Bold.ttf);font-weight:700}
@font-face{font-family:PlexAr;src:url(file:///fonts/IBMPlexSansArabic-Regular.ttf);font-weight:400}
@font-face{font-family:PlexAr;src:url(file:///fonts/IBMPlexSansArabic-SemiBold.ttf);font-weight:600}
@font-face{font-family:PlexAr;src:url(file:///fonts/IBMPlexSansArabic-Bold.ttf);font-weight:700}
*{box-sizing:border-box;margin:0;padding:0}
html,body{width:1920px;height:1080px;overflow:hidden;font-family:Plex,PlexAr,sans-serif;color:#fff;background:transparent}
.ar{font-family:PlexAr,Plex,sans-serif;direction:rtl}
.abs{position:absolute}
.chip{display:inline-flex;align-items:center;gap:10px;height:34px;padding:0 16px;border-radius:17px;background:${P.panel};border:1px solid ${P.line};font-size:17px;font-weight:600;color:#fff;white-space:nowrap}
.chip i{width:9px;height:9px;border-radius:50%;background:${P.accent};display:inline-block}
.chip .sep{opacity:.45}
.mark svg{width:100%;height:100%}
`;
const page = await (await chromium.launch()).newPage({ viewport: { width: 1920, height: 1080 } });
async function render(name, body, transparent = true) {
  const file = path.join(dir, `${name}.html`);
  fs.writeFileSync(file, `<!doctype html><html><head><meta charset="utf-8"><style>${css}</style></head><body>${body}</body></html>`);
  await page.goto('file://' + file);
  await page.evaluate(() => document.fonts.ready);
  await page.screenshot({ path: path.join(dir, `${name}.png`), omitBackground: transparent });
  fs.rmSync(file);
}
const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;');
const bgStyle = `background:radial-gradient(1200px 700px at 78% 18%, ${P.glow}, transparent 60%),radial-gradient(900px 600px at 10% 90%, rgba(255,255,255,.05), transparent 60%),linear-gradient(135deg, ${P.bg1} 0%, ${P.bg1} 45%, ${P.bg2} 100%)`;

// ------------------------------------------------------------------------------------------------------- background
const ph = L.phone, w = L.window;
const phoneChip = AR
  ? `<div class="abs ar" style="left:${ph.x - ph.bezel}px;width:${ph.w + 2 * ph.bezel}px;top:40px;display:flex"><span class="chip"><i style="background:${P.dot}"></i>تطبيق المواطن</span></div>`
  : `<div class="abs" style="left:${ph.x - ph.bezel}px;top:40px"><span class="chip"><i style="background:${P.dot}"></i>Citizen app<span class="sep">·</span><span class="ar">تطبيق المواطن</span></span></div>`;
const brandTag = AR
  ? `<div class="abs" style="left:${w.x}px;top:44px;display:flex;align-items:center;gap:10px;font-size:16px;color:${P.muted}">
      <span class="mark" style="width:26px;height:26px;display:inline-block">${markSvg}</span><span class="ar" style="font-weight:700;color:#fff;font-size:19px">${esc(brand.nameAr)}</span><span>${esc(brand.nameEn)}</span></div>`
  : `<div class="abs" style="left:${w.x + w.w - 330}px;top:44px;width:330px;text-align:right;font-size:15px;color:${P.muted};display:flex;justify-content:flex-end;align-items:center;gap:10px">
      <span class="mark" style="width:26px;height:26px;display:inline-block">${markSvg}</span><span style="font-weight:600;color:#fff">${esc(brand.nameEn)}</span><span class="ar">${esc(brand.nameAr)}</span></div>`;
await render('bg', `<div class="abs" style="inset:0;${bgStyle}"></div>
  ${phoneChip}
  ${brandTag}
  <div class="abs" style="left:${ph.x}px;top:${ph.y}px;width:${ph.w}px;height:${ph.h}px;border-radius:${ph.radius}px;background:#F7F1E8"></div>
  <div class="abs" style="left:${w.x}px;top:${w.y}px;width:${w.w}px;height:${w.h}px;background:#F7F1E8"></div>`, false);

// ---------------------------------------------------------------------------------- frames (drawn over the videos)
const notch = `<div class="abs" style="left:${ph.x + ph.w / 2 - 60}px;top:${ph.y - ph.bezel + 4}px;width:120px;height:8px;border-radius:4px;background:#1b1f2a"></div>`;
await render('frame', `
  <svg class="abs" style="left:0;top:0" width="1920" height="1080">
    <defs><mask id="m"><rect width="1920" height="1080" fill="white"/>
      <rect x="${ph.x}" y="${ph.y}" width="${ph.w}" height="${ph.h}" rx="${ph.radius}" fill="black"/>
      <rect x="${w.x}" y="${w.y}" width="${w.w}" height="${w.h}" fill="black"/></mask></defs>
    <rect x="${ph.x - ph.bezel}" y="${ph.y - ph.bezel}" width="${ph.w + 2 * ph.bezel}" height="${ph.h + 2 * ph.bezel}" rx="${ph.radius + ph.bezel}" fill="#05070D" mask="url(#m)"/>
    <rect x="${ph.x - ph.bezel + 1.5}" y="${ph.y - ph.bezel + 1.5}" width="${ph.w + 2 * ph.bezel - 3}" height="${ph.h + 2 * ph.bezel - 3}" rx="${ph.radius + ph.bezel - 1.5}" fill="none" stroke="rgba(255,255,255,.18)" stroke-width="1.5"/>
    <rect x="${w.x}" y="${w.y - w.bar}" width="${w.w}" height="${w.h + w.bar}" rx="${w.radius}" fill="#E9ECF2" mask="url(#m)"/>
    <rect x="${w.x}" y="${w.y - w.bar}" width="${w.w}" height="${w.h + w.bar}" rx="${w.radius}" fill="none" stroke="rgba(255,255,255,.22)" stroke-width="1.5"/>
    <circle cx="${w.x + 22}" cy="${w.y - w.bar / 2}" r="6" fill="#FF5F57"/><circle cx="${w.x + 42}" cy="${w.y - w.bar / 2}" r="6" fill="#FEBC2E"/><circle cx="${w.x + 62}" cy="${w.y - w.bar / 2}" r="6" fill="#28C840"/>
    <rect x="${w.x + w.w / 2 - 210}" y="${w.y - w.bar + 8}" width="420" height="22" rx="11" fill="#fff"/>
  </svg>
  ${notch}
  <div class="abs" style="left:${w.x + w.w / 2 - 210}px;top:${w.y - w.bar + 8}px;width:420px;height:22px;display:flex;align-items:center;justify-content:center;gap:6px;font-size:13px;color:#4F5B78">
    <svg width="11" height="11" viewBox="0 0 24 24"><path fill="#4F5B78" d="M6 10V7a6 6 0 1 1 12 0v3h1a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V11a1 1 0 0 1 1-1h1Zm2 0h8V7a4 4 0 1 0-8 0v3Z"/></svg>
    ${AR ? `<span class="ar">${esc(brand.nameAr)} · البوابة</span>` : `${esc(brand.nameEn)} · portal`}</div>`);

// ------------------------------------------------------- alpha masks (rounded corners of the phone screen and window)
async function mask(name, width, height, radius) {
  await page.setViewportSize({ width, height });
  await render(name, `<div class="abs" style="inset:0;background:#000"></div><div class="abs" style="inset:0;background:#fff;border-radius:${radius}"></div>`, false);
  await page.setViewportSize({ width: 1920, height: 1080 });
}
await mask('phone-mask', ph.w, ph.h, `${ph.radius}px`);
await mask('window-mask', w.w, w.h, `0 0 ${w.radius}px ${w.radius}px`);

// --------------------------------------------------------------------------------------------- captions per shot
const c = L.caption;
for (const s of shots.shots.filter(() => AR)) {
  // Arabic-only caption: right-to-left bar, step number on the right; the window label sits over the window's right edge.
  await render(`cap-${s.id}`, `
    <div class="abs ar" style="left:${w.x}px;width:${w.w}px;top:44px;display:flex"><span class="chip"><i></i>${esc(s.label)}</span></div>
    <div class="abs ar" style="left:${c.x}px;top:${c.y}px;width:${c.w}px;height:${c.h}px;border-radius:20px;background:rgba(6,12,30,.72);border:1px solid ${P.line};
         display:flex;align-items:center;padding:0 28px;gap:24px">
      <div style="flex:none;width:58px;height:58px;border-radius:50%;background:${P.accent};color:${P.accentText};display:flex;align-items:center;justify-content:center;font-size:28px;font-weight:700">${digits(s.step)}</div>
      <div style="flex:1;min-width:0;display:flex;align-items:baseline;gap:26px">
        <div style="flex:none;font-size:34px;font-weight:700;line-height:1.2;white-space:nowrap">${esc(s.ar[0])}</div>
        <div style="flex:1;min-width:0;font-size:24px;line-height:1.3;color:${P.muted};white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(s.ar[1])}</div>
      </div>
    </div>`);
}
for (const s of shots.shots.filter(() => !AR)) {
  await render(`cap-${s.id}`, `
    <div class="abs" style="left:${w.x}px;top:44px"><span class="chip"><i></i>${esc(s.label[0])}<span class="sep">·</span><span class="ar">${esc(s.label[1])}</span></span></div>
    <div class="abs" style="left:${c.x}px;top:${c.y}px;width:${c.w}px;height:${c.h}px;border-radius:20px;background:rgba(6,12,30,.72);border:1px solid ${P.line};
         display:flex;align-items:center;padding:0 26px;gap:22px;backdrop-filter:blur(6px)">
      <div style="flex:none;width:54px;height:54px;border-radius:50%;background:${P.accent};color:${P.accentText};display:flex;align-items:center;justify-content:center;font-size:24px;font-weight:700">${s.step}</div>
      <div style="flex:1;min-width:0">
        <div style="font-size:29px;font-weight:700;line-height:1.15;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(s.en[0])}</div>
        <div style="font-size:19px;line-height:1.35;color:${P.muted};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;margin-top:4px">${esc(s.en[1])}</div>
      </div>
      <div style="flex:none;width:1px;height:64px;background:${P.line}"></div>
      <div class="ar" style="flex:1;min-width:0;text-align:right">
        <div style="font-size:30px;font-weight:700;line-height:1.2;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(s.ar[0])}</div>
        <div style="font-size:21px;line-height:1.35;color:${P.muted};white-space:nowrap;overflow:hidden;text-overflow:ellipsis;margin-top:2px">${esc(s.ar[1])}</div>
      </div>
    </div>`);
}

// ------------------------------------------------------------------------------------------------------- title
if (AR) await render('title', `<div class="abs" style="inset:0;${bgStyle}"></div>
  <div class="abs ar" style="inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;text-align:center">
    <div class="mark" style="width:170px;height:170px">${markSvg}</div>
    <div style="margin-top:30px;font-size:118px;font-weight:700;line-height:1.05">${esc(brand.nameAr)}</div>
    <div style="margin-top:8px;font-family:Plex;direction:ltr;font-size:30px;font-weight:600;letter-spacing:.32em;color:${P.muted}">${esc(brand.nameEn)}</div>
    <div style="margin-top:26px;font-size:34px;color:${P.muted}">${esc(brand.taglineAr)}</div>
    <div style="margin-top:58px;font-size:44px;font-weight:700">المنصة الوطنية للطوارئ الطبية والإخلاء للمواطنين السعوديين في الخارج</div>
    <div style="margin-top:62px"><span class="chip" style="font-size:22px;height:44px;padding:0 22px"><i></i>عرض توضيحي للمنتج</span></div>
    <div style="position:absolute;bottom:42px;font-size:19px;color:${P.muted}">منصة مقترحة – بيئة تجريبية ببيانات افتراضية</div>
  </div>`, false);
else await render('title', `<div class="abs" style="inset:0;${bgStyle}"></div>
  <div class="abs" style="inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;text-align:center">
    <div class="mark" style="width:170px;height:170px">${markSvg}</div>
    <div style="margin-top:34px;font-size:92px;font-weight:700;letter-spacing:.02em;line-height:1">${esc(brand.nameEn)} <span style="opacity:.45">·</span> <span class="ar">${esc(brand.nameAr)}</span></div>
    <div style="margin-top:22px;font-size:30px;color:${P.muted}">${esc(brand.taglineEn)} <span style="opacity:.5">·</span> <span class="ar">${esc(brand.taglineAr)}</span></div>
    <div style="margin-top:64px;font-size:34px;font-weight:600">National medical emergency &amp; evacuation platform for Saudi citizens abroad</div>
    <div class="ar" style="margin-top:14px;font-size:36px;font-weight:600">المنصة الوطنية للطوارئ الطبية والإخلاء للمواطنين السعوديين في الخارج</div>
    <div style="margin-top:70px;display:flex;gap:14px"><span class="chip" style="font-size:19px;height:40px;padding:0 20px"><i></i>Product demonstration<span class="sep">·</span><span class="ar">عرض توضيحي للمنتج</span></span></div>
    <div style="position:absolute;bottom:42px;font-size:17px;color:${P.muted}">Proposed platform – demonstration environment with synthetic data <span style="opacity:.5">·</span> <span class="ar">منصة مقترحة – بيئة تجريبية ببيانات افتراضية</span></div>
  </div>`, false);

// ----------------------------------------------------------------------------------------------------- closing
const points = [
  ['SOS in seconds — even without a connection', 'طلب طوارئ خلال ثوانٍ حتى دون اتصال'],
  ['A live national operations centre', 'مركز عمليات وطني يعمل لحظياً'],
  ['Travel insurance cover that activates itself', 'تغطية تأمينية تُفعَّل تلقائياً عند السفر'],
  ['Insurers, hospitals and embassies on one platform', 'شركات التأمين والمستشفيات والسفارات في منصة واحدة'],
  ['Medical evacuation from request to arrival', 'إخلاء طبي من الطلب حتى الوصول'],
  ['SLAs, audit trail and executive dashboards', 'مستويات خدمة وسجل تدقيق ولوحات قيادة تنفيذية'],
  ['Arabic and English on every screen', 'العربية والإنجليزية في كل الشاشات']
];
if (AR) await render('closing', `<div class="abs" style="inset:0;${bgStyle}"></div>
  <div class="abs ar" style="left:0;right:0;top:100px;display:flex;flex-direction:column;align-items:center">
    <div style="display:flex;align-items:center;gap:22px"><div class="mark" style="width:78px;height:78px">${markSvg}</div>
      <div style="font-size:60px;font-weight:700">ما تقدمه ${esc(brand.nameAr)}</div></div>
    <div style="margin-top:56px;width:1240px;display:flex;flex-direction:column;gap:16px">
      ${points.map(([, ar]) => `<div style="display:flex;align-items:center;gap:22px;padding:16px 30px;border-radius:16px;background:${P.panel};border:1px solid ${P.line}">
        <svg width="32" height="32" viewBox="0 0 24 24" style="flex:none"><circle cx="12" cy="12" r="11" fill="${P.accent}"/><path d="M7 12.5l3.2 3.2L17.5 8.5" fill="none" stroke="#fff" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"/></svg>
        <div style="flex:1;font-size:33px;font-weight:600">${esc(ar)}</div></div>`).join('')}
    </div>
    <div style="margin-top:44px;font-size:20px;color:${P.muted};text-align:center">بيئة تجريبية ببيانات افتراضية، ولا يُقصد بها أي ربط فعلي بجهات حكومية أو شركات تأمين أو مستشفيات أو أي اعتماد رسمي.</div>
  </div>`, false);
else await render('closing', `<div class="abs" style="inset:0;${bgStyle}"></div>
  <div class="abs" style="left:0;right:0;top:92px;display:flex;flex-direction:column;align-items:center">
    <div style="display:flex;align-items:center;gap:22px"><div class="mark" style="width:74px;height:74px">${markSvg}</div>
      <div style="font-size:54px;font-weight:700">What ${esc(brand.nameEn)} brings <span style="opacity:.45">·</span> <span class="ar">ما تقدمه ${esc(brand.nameAr)}</span></div></div>
    <div style="margin-top:58px;width:1500px;display:flex;flex-direction:column;gap:16px">
      ${points.map(([en, ar]) => `<div style="display:flex;align-items:center;gap:22px;padding:15px 26px;border-radius:16px;background:${P.panel};border:1px solid ${P.line}">
        <svg width="30" height="30" viewBox="0 0 24 24" style="flex:none"><circle cx="12" cy="12" r="11" fill="${P.accent}"/><path d="M7 12.5l3.2 3.2L17.5 8.5" fill="none" stroke="#fff" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"/></svg>
        <div style="flex:1;font-size:29px;font-weight:600">${esc(en)}</div>
        <div class="ar" style="flex:1;font-size:30px;font-weight:600;text-align:right">${esc(ar)}</div></div>`).join('')}
    </div>
    <div style="margin-top:46px;font-size:18px;color:${P.muted};text-align:center;line-height:1.6">Demonstration environment with synthetic data. No real government, insurer or hospital connectivity, and no endorsement, is implied.<br>
      <span class="ar">بيئة تجريبية ببيانات افتراضية، ولا يُقصد بها أي ربط فعلي بجهات حكومية أو شركات تأمين أو مستشفيات أو أي اعتماد رسمي.</span></div>
  </div>`, false);

console.log('overlays rendered for brand', brand.brand, '→', fs.readdirSync(dir).length, 'files');
process.exit(0);
