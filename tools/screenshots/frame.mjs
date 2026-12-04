// Presentation versions of the screenshots: phone-framed and window-framed PNGs on a transparent background, plus one
// overview sheet per group with the Arabic captions. Input: OUT/raw/*, OUT/captions.json. Output: OUT/framed/*, OUT/overview-*.png
import { chromium } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { BASE, OUT } from '../demo-video/lib.mjs';

const captions = JSON.parse(fs.readFileSync(path.join(OUT, 'captions.json'), 'utf8'));
const brand = await (await fetch(`${BASE}/api/app/branding`)).json();
fs.writeFileSync(path.join(OUT, 'brand.json'), JSON.stringify(brand));
const markSvg = fs.existsSync(`/branding/${brand.brand}/mark-reversed.svg`)
  ? fs.readFileSync(`/branding/${brand.brand}/mark-reversed.svg`, 'utf8').replace(/<\?xml[^>]*>/, '') : '';
const bg = brand.brand === 'classic' ? 'linear-gradient(135deg,#0B2E25,#17654F)' : 'radial-gradient(1400px 900px at 80% 10%, rgba(47,107,255,.28), transparent 60%),linear-gradient(135deg,#0E1B3D 0%,#0E1B3D 45%,#1A3170 100%)';
const css = `
@font-face{font-family:PlexAr;src:url(file:///fonts/IBMPlexSansArabic-SemiBold.ttf);font-weight:600}
@font-face{font-family:PlexAr;src:url(file:///fonts/IBMPlexSansArabic-Bold.ttf);font-weight:700}
@font-face{font-family:Plex;src:url(file:///fonts/IBMPlexSans-SemiBold.ttf);font-weight:600}
*{margin:0;padding:0;box-sizing:border-box} html,body{background:transparent;font-family:PlexAr,Plex,sans-serif;color:#fff}`;
const browser = await chromium.launch();
const page = await browser.newPage();
const img = (group, file) => `file://${path.join(OUT, 'raw', group, file)}`;

async function render(html, width, height, out, transparent = true) {
  await page.setViewportSize({ width, height });
  const tmp = path.join(OUT, '_render.html');
  fs.writeFileSync(tmp, `<!doctype html><html><head><meta charset="utf-8"><style>${css}</style></head><body>${html}</body></html>`);
  await page.goto('file://' + tmp);
  await page.evaluate(async () => { await document.fonts.ready; await Promise.all([...document.images].map((i) => i.decode().catch(() => {}))); });
  fs.mkdirSync(path.dirname(out), { recursive: true });
  await page.screenshot({ path: out, omitBackground: transparent });
  fs.rmSync(tmp);
}

// --------------------------------------------------------------------- phone frame (1170×2532 screen, 3× pixels)
const PB = 42, PR = 126; // bezel and screen corner radius (px)
for (const c of captions.filter((x) => x.group === 'mobile')) {
  const w = 1170 + 2 * PB, h = 2532 + 2 * PB;
  await render(`<div style="position:absolute;left:0;top:0;width:${w}px;height:${h}px;border-radius:${PR + PB}px;background:#05070D;box-shadow:inset 0 0 0 4px rgba(255,255,255,.16)">
      <img src="${img('mobile', c.file)}" style="position:absolute;left:${PB}px;top:${PB}px;width:1170px;height:2532px;border-radius:${PR}px">
      <div style="position:absolute;left:${w / 2 - 110}px;top:12px;width:220px;height:16px;border-radius:8px;background:#1b1f2a"></div></div>`,
    w, h, path.join(OUT, 'framed', 'mobile', c.file));
}

// ------------------------------------------------------------------- window frame (2880×1800 page, 2× pixels)
const BAR = 76, WR = 28;
for (const c of captions.filter((x) => x.group === 'portal')) {
  const w = 2880, h = 1800 + BAR;
  await render(`<div style="position:absolute;inset:0;border-radius:${WR}px;overflow:hidden;background:#E9ECF2">
      <div style="position:absolute;left:0;right:0;top:0;height:${BAR}px;display:flex;align-items:center;gap:16px;padding:0 30px">
        <i style="width:24px;height:24px;border-radius:50%;background:#FF5F57"></i><i style="width:24px;height:24px;border-radius:50%;background:#FEBC2E"></i><i style="width:24px;height:24px;border-radius:50%;background:#28C840"></i>
        <div style="margin:0 auto;width:840px;height:44px;border-radius:22px;background:#fff;color:#4F5B78;font-size:26px;display:flex;align-items:center;justify-content:center;direction:rtl">${brand.nameAr} · البوابة</div>
      </div>
      <img src="${img('portal', c.file)}" style="position:absolute;left:0;top:${BAR}px;width:2880px;height:1800px"></div>`,
    w, h, path.join(OUT, 'framed', 'portal', c.file));
}

// --------------------------------------------------------------------------------------------- overview sheets
async function overview(group, cols, thumbW, thumbH, title) {
  const items = captions.filter((x) => x.group === group);
  const rows = Math.ceil(items.length / cols);
  const gap = 34, cap = 74, pad = 70, head = 150;
  const width = pad * 2 + cols * thumbW + (cols - 1) * gap;
  const height = head + pad + rows * (thumbH + cap) + (rows - 1) * gap;
  await render(`<div style="position:absolute;inset:0;background:${bg}"></div>
    <div style="position:absolute;right:${pad}px;top:46px;display:flex;align-items:center;gap:18px;direction:rtl">
      <span style="width:58px;height:58px;display:inline-block">${markSvg.replace('<svg', '<svg style="width:100%;height:100%"')}</span>
      <span style="font-size:44px;font-weight:700">${title}</span><span style="font-size:24px;opacity:.7">${brand.nameAr} · بيانات افتراضية</span></div>
    <div style="position:absolute;right:${pad}px;top:${head}px;display:grid;direction:rtl;grid-template-columns:repeat(${cols},${thumbW}px);gap:${gap}px">
      ${items.map((c) => `<div><img src="${img(group, c.file)}" style="display:block;width:${thumbW}px;height:${thumbH}px;border-radius:${group === 'mobile' ? 28 : 10}px;box-shadow:0 8px 30px rgba(0,0,0,.35)">
        <div style="height:${cap}px;padding-top:12px;font-size:21px;font-weight:600;line-height:1.35;direction:rtl;text-align:right">
          <span style="opacity:.6;font-family:Plex">${c.file.slice(0, 2)}</span> ${c.ar}</div></div>`).join('')}
    </div>`, width, height, path.join(OUT, `overview-${group}.png`), false);
}
await overview('mobile', 7, 300, 649, 'تطبيق المواطن');
await overview('portal', 4, 560, 350, 'بوابات المنصة');
console.log('framed + overview sheets written');
await browser.close();
