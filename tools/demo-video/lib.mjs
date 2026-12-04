// Shared helpers for the MA'AKOM product-demo recording (tools/demo-video). Runs in the Playwright container.
import { expect } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';

export const BASE = (process.env.MAAKOM_BASE_URL ?? 'http://localhost:8080').replace(/\/$/, '');
export const OUT = process.env.OUT ?? '/out';
const ACCESS_FIELD = 'access' + '_token';

// ------------------------------------------------------------------------------------------------------------- timeline
const T0 = Date.now();
export const marks = [];
export const now = () => (Date.now() - T0) / 1000;
/** Records a named point on the shared timeline (seconds since start); the composer cuts shots between marks. */
export function mark(name) {
  marks.push({ name, t: now() });
  console.log(`MARK ${now().toFixed(2).padStart(7)}  ${name}`);
}
export const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// ------------------------------------------------------------------------------------------------------------- capture
/**
 * Full-quality capture of one page through the DevTools screencast: every repaint is saved as a JPEG with its time on the
 * shared timeline. (Playwright's built-in video is low bit-rate; this keeps text sharp.)
 */
export async function startCapture(page, name, { maxWidth, maxHeight }) {
  const dir = path.join(OUT, 'frames', name);
  fs.rmSync(dir, { recursive: true, force: true });
  fs.mkdirSync(dir, { recursive: true });
  const cdp = await page.context().newCDPSession(page);
  const frames = [];
  cdp.on('Page.screencastFrame', (f) => {
    const t = f.metadata?.timestamp ? f.metadata.timestamp - T0 / 1000 : now();
    const file = path.join(dir, `${String(frames.length).padStart(6, '0')}.jpg`);
    fs.writeFileSync(file, Buffer.from(f.data, 'base64'));
    frames.push({ file: path.basename(file), t });
    cdp.send('Page.screencastFrameAck', { sessionId: f.sessionId }).catch(() => {});
  });
  await cdp.send('Page.startScreencast', { format: 'jpeg', quality: 92, maxWidth, maxHeight, everyNthFrame: 1 });
  return {
    async stop() {
      await cdp.send('Page.stopScreencast').catch(() => {});
      fs.writeFileSync(path.join(dir, 'index.json'), JSON.stringify(frames));
      return frames.length;
    }
  };
}

// ------------------------------------------------------------------------------------------------- cursor / tap overlay
/** Visible pointer for the video: an arrow cursor (portal) or a touch circle (phone), plus a ripple on every press. */
export function pointerOverlay(kind) {
  return `(() => {
    const KIND = ${JSON.stringify(kind)};
    const install = () => {
      if (document.getElementById('__mk_ptr')) return;
      const st = document.createElement('style');
      st.textContent = \`
        #__mk_ptr{position:fixed;left:0;top:0;z-index:2147483647;pointer-events:none;transform:translate(-200px,-200px);transition:opacity .25s}
        #__mk_ptr.mouse{width:26px;height:26px;margin:-2px 0 0 -2px}
        #__mk_ptr.touch{width:44px;height:44px;margin:-22px 0 0 -22px;border-radius:50%;background:rgba(47,107,255,.22);border:2px solid rgba(47,107,255,.85);opacity:0}
        .__mk_rip{position:fixed;z-index:2147483646;pointer-events:none;width:16px;height:16px;margin:-8px 0 0 -8px;border-radius:50%;
          border:3px solid rgba(47,107,255,.9);animation:__mk_r .55s ease-out forwards}
        @keyframes __mk_r{from{transform:scale(.4);opacity:1}to{transform:scale(3.4);opacity:0}}\`;
      document.documentElement.appendChild(st);
      const p = document.createElement('div');
      p.id = '__mk_ptr'; p.className = KIND;
      if (KIND === 'mouse') p.innerHTML = '<svg viewBox="0 0 24 24" width="26" height="26"><path d="M3 2l7.5 19 2.6-7.6L21 10.8z" fill="#0E1B3D" stroke="#fff" stroke-width="1.6" stroke-linejoin="round"/></svg>';
      document.documentElement.appendChild(p);
      let hide;
      addEventListener('mousemove', (e) => {
        p.style.transform = 'translate(' + e.clientX + 'px,' + e.clientY + 'px)';
        if (KIND === 'touch') { p.style.opacity = '1'; clearTimeout(hide); hide = setTimeout(() => (p.style.opacity = '0'), 900); }
      }, true);
      addEventListener('mousedown', (e) => {
        const r = document.createElement('div');
        r.className = '__mk_rip'; r.style.left = e.clientX + 'px'; r.style.top = e.clientY + 'px';
        document.documentElement.appendChild(r); setTimeout(() => r.remove(), 700);
      }, true);
    };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', install); else install();
  })();`;
}

/** Moves the visible pointer smoothly onto the element, pauses, then clicks it. */
export async function tap(page, locator, { steps = 22, pause = 280 } = {}) {
  await locator.waitFor({ state: 'visible', timeout: 45_000 });
  await locator.scrollIntoViewIfNeeded().catch(() => {});
  const box = await locator.boundingBox();
  if (box) await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2, { steps });
  await sleep(pause);
  await locator.click();
}

/** Types visibly, character by character. */
export async function typeInto(page, locator, text, { delay = 45 } = {}) {
  await tap(page, locator);
  await locator.pressSequentially(text, { delay });
}

// --------------------------------------------------------------------------------------------------------- Flutter web
export async function enableFlutterSemantics(page) {
  // The placeholder can exist before Flutter listens to it (slow first frame, high pixel ratio): click until the tree appears.
  for (let attempt = 0; attempt < 15; attempt++) {
    if ((await page.locator('flt-semantics[role]').count()) > 0) return;
    await page.locator('flt-semantics-placeholder').waitFor({ state: 'attached', timeout: 60_000 }).catch(() => {});
    await page.evaluate(() => document.querySelector('flt-semantics-placeholder')?.click());
    await sleep(1000);
  }
  await expect(page.locator('flt-semantics[role]').first()).toBeAttached();
}
export const flutterButton = (page, name) => page.getByRole('button', { name }).first();
export const flutterText = (page, text) => page.locator('flt-semantics').filter({ hasText: text }).or(page.getByLabel(text)).first();

/** Accessible names on screen (for exploration). */
export async function describe(page) {
  return page.evaluate(() => {
    const seen = new Set();
    const out = [];
    document.querySelectorAll('flt-semantics, button, a, [role], input, textarea, select').forEach((el) => {
      const role = el.getAttribute('role') || el.tagName.toLowerCase();
      const name = (el.getAttribute('aria-label') || el.textContent || '').replace(/\s+/g, ' ').trim().slice(0, 90);
      const key = role + '|' + name;
      if (name && !seen.has(key) && ['button', 'link', 'heading', 'textbox', 'input', 'textarea', 'tab', 'a', 'checkbox', 'select'].includes(role)) {
        seen.add(key);
        out.push(`${role}: ${name}`);
      }
    });
    return out;
  });
}

// --------------------------------------------------------------------------------------------------------------- API
/** API session through the demo-only password-grant client (same as the scenario suite); for partner steps off camera. */
export async function api(userName) {
  const form = new URLSearchParams({
    grant_type: 'password',
    client_id: 'Maakom_E2E',
    client_secret: process.env.MAAKOM_TEST_CLIENT_SECRET ?? '',
    username: userName,
    password: process.env.MAAKOM_DEMO_PASSWORD ?? '',
    scope: 'openid profile roles Maakom'
  });
  const res = await fetch(`${BASE}/connect/token`, { method: 'POST', body: form });
  if (!res.ok) throw new Error(`sign-in ${userName}: ${res.status} ${await res.text()}`);
  const bearer = (await res.json())[ACCESS_FIELD];
  const call = async (method, p, body, query) => {
    const url = new URL(BASE + p);
    if (query) for (const [k, v] of Object.entries(query)) url.searchParams.set(k, String(v));
    const r = await fetch(url, {
      method,
      headers: { Authorization: `Bearer ${bearer}`, 'Content-Type': 'application/json', Accept: 'application/json', 'Accept-Language': 'en' },
      body: body === undefined ? undefined : JSON.stringify(body)
    });
    const text = await r.text();
    if (!r.ok) throw new Error(`${method} ${p} → ${r.status} ${text.slice(0, 300)}`);
    return text ? JSON.parse(text) : undefined;
  };
  return {
    get: (p, q) => call('GET', p, undefined, q),
    post: (p, b) => call('POST', p, b ?? {}),
    put: (p, b) => call('PUT', p, b ?? {})
  };
}

/**
 * Swipes away the citizen app's in-app notifications (Flutter keeps a notification that has an action open while
 * accessibility is on, which the automation needs). Shows as a swipe of the touch indicator.
 */
export async function dismissToasts(page, { max = 6, name = /^Open case$/ } = {}) {
  const open = page.getByRole('button', { name });
  for (let i = 0; i < max && (await open.count()) > 0; i++) {
    const box = await open.first().boundingBox();
    if (!box) break;
    const x = 140, y = box.y + box.height / 2;
    await page.mouse.move(x, y, { steps: 8 });
    await page.mouse.down();
    for (let k = 1; k <= 10; k++) { await page.mouse.move(x, y + k * 18); await sleep(18); }
    await page.mouse.up();
    await sleep(900);
  }
}

/** A visible Flutter icon button by its label; a tooltip doubles the accessible name ("Back Back") once hovered. */
export function iconButton(page, label) {
  const e = label.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  return page.getByRole('button', { name: new RegExp(`^${e}( ${e})?$`) }).filter({ visible: true }).first();
}
