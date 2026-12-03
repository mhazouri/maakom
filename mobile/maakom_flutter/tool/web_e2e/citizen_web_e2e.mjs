// End-to-end check of the Flutter Web build against the running MA'AKOM API (manual verification aid).
//
//   docker run --rm --network host -v maakom_pw_node:/e2e -v "$PWD/tool/web_e2e:/script:ro" -v "$OUT:/out" \
//     -e APP_URL=http://localhost:5300/citizen/ -e USER=citizen.france -e PASS='DevDemo#2026pass' \
//     mcr.microsoft.com/playwright:v1.64.0-noble sh -c "cd /e2e && npm i --silent playwright@1.64.0 && node /script/citizen_web_e2e.mjs"
//
// Flutter Web draws on a canvas; the script enables Flutter's accessibility tree (the same DOM a screen reader
// uses) and drives the app through roles/labels. Screenshots are written to /out.
import { createRequire } from 'module';
const require = createRequire('/e2e/');
const { chromium } = require('playwright');

const APP = process.env.APP_URL ?? 'http://localhost:5300/citizen/';
const USER = process.env.USER ?? 'citizen.france';
const PASS = process.env.PASS ?? 'DevDemo#2026pass';
const OUT = process.env.OUT ?? '/out';
const results = [];
const step = (name, ok, extra = '') => { results.push({ name, ok, extra }); console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${extra ? '  – ' + extra : ''}`); };

const browser = await chromium.launch();
const context = await browser.newContext({
  locale: 'en-US',
  viewport: { width: 430, height: 932 },
  deviceScaleFactor: 2,
  geolocation: { latitude: 48.8566, longitude: 2.3522, accuracy: 20 },
  permissions: ['geolocation'],
});
const page = await context.newPage();
const consoleErrors = [];
page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
page.on('pageerror', (e) => consoleErrors.push(String(e)));

async function enableSemantics() {
  await page.waitForFunction(() => document.querySelector('flt-semantics-placeholder') || document.querySelector('flt-semantics'), null, { timeout: 60000 });
  await page.evaluate(() => { const p = document.querySelector('flt-semantics-placeholder'); if (p) p.click(); });
  await page.waitForTimeout(500);
}
const shot = (n) => page.screenshot({ path: `${OUT}/${n}.png` });
const esc = (t) => t.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
/** Taps the first accessible node whose label contains [text] (buttons first, then any text). */
async function tapText(text, opts = {}) {
  const re = new RegExp(esc(text));
  const candidates = [page.getByRole('button', { name: re }), page.getByRole('radio', { name: re }), page.getByText(re)];
  const deadline = Date.now() + (opts.timeout ?? 20000);
  while (Date.now() < deadline) {
    for (const c of candidates) {
      const n = await c.count();
      for (let i = 0; i < n; i++) {
        // Flutter paints on a canvas: click the centre of the accessibility node through the real pointer path.
        const box = await c.nth(i).boundingBox();
        if (box && box.width > 0 && box.height > 0) {
          await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);
          await page.waitForTimeout(300);
          return;
        }
      }
    }
    await page.waitForTimeout(250);
  }
  throw new Error(`not found: ${text}`);
}
async function tapRole(_role, name, timeout = 20000) {
  await tapText(name, { timeout });
}
async function visible(text, timeout = 20000) {
  const re = typeof text === 'string' ? new RegExp(esc(text)) : text;
  const deadline = Date.now() + timeout;
  while (Date.now() < deadline) {
    if (await page.getByText(re).count() || await page.getByRole('button', { name: re }).count() || await page.getByLabel(re).count()) return true;
    await page.waitForTimeout(250);
  }
  return false;
}

try {
  await page.goto(APP, { waitUntil: 'load' });
  await enableSemantics();

  // 1. Language selection – Arabic is the default.
  step('language screen (Arabic default)', await visible('اختر لغتك', 60000));
  await shot('01-language');
  await tapText('English', { exact: true });
  await page.waitForTimeout(400);
  await tapRole('button', 'Continue');

  // 2. Onboarding → privacy & permissions.
  step('onboarding step 1', await visible('Emergency help abroad'));
  await shot('02-onboarding');
  await tapRole('button', 'Skip');
  step('privacy & permissions', await visible('Privacy & permissions'));
  await shot('03-privacy');
  await tapRole('button', 'I understand – continue');

  // 3. Sign-in (OIDC authorization code + PKCE against the server login page).
  step('sign-in screen shows both methods', (await visible('Username and password')) && (await visible('National ID (Nafath – simulated)')));
  await shot('04-signin');
  await tapRole('button', 'Sign in');
  await page.waitForURL(/\/Account\/Login/, { timeout: 30000 });
  step('redirected to server login page', true, page.url().split('?')[0]);
  await page.click('a[href="#password"]');
  await page.fill('#UserName', USER);
  await page.fill('#Password', PASS);
  await page.screenshot({ path: `${OUT}/05-server-login.png` });
  await page.click('[data-testid=login-submit]');
  await page.waitForURL((u) => u.toString().startsWith(APP), { timeout: 30000 });
  await enableSemantics();

  // 4. Home: greeting, active insurance card, SOS.
  const homeOk = await visible('Good', 30000);
  step('home screen with greeting', homeOk);
  step('address bar cleaned (no code/state)', !page.url().includes('code='), page.url());
  const cardActive = await visible('Active', 20000);
  step('digital insurance card is Active', cardActive);
  await page.waitForTimeout(1500);
  await shot('06-home');

  // 5. SOS: confirmation step, category, send, server reference.
  await page.getByRole('button', { name: /SOS – request emergency medical help/ }).first().click();
  step('SOS confirmation screen with guidance', await visible('does not dispatch ambulances'));
  await page.waitForTimeout(1500); // GPS capture
  await tapText('Injury / trauma', { exact: true });
  await shot('07-sos');
  await tapRole('button', 'Send emergency request');
  step('confirmation dialog', await visible('Send the emergency request now?'));
  await shot('08-sos-confirm');
  await tapRole('button', 'Yes, send now');
  const received = await visible("Received by MA'AKOM", 30000);
  const refText = received
    ? await page.evaluate(() => (document.body.innerText.match(/MAK-\d{4}-\d+/) || [null])[0]
        ?? [...document.querySelectorAll('[aria-label]')].map((e) => e.getAttribute('aria-label')).join(' ').match(/MAK-\d{4}-\d+/)?.[0] ?? null)
    : null;
  step('SOS received by MA\'AKOM with reference', received && !!refText, refText ?? '');
  await page.waitForTimeout(1500);
  await shot('09-case');
  step('case screen shows status/timeline', (await visible('Timeline')) || (await visible('Progress')));

  // 6. Chat with the operations centre.
  await tapRole('button', 'Messages');
  await visible('Operations centre');
  const msg = `E2E web message ${new Date().toISOString().slice(11, 19)}`;
  const input = page.getByRole('textbox').first();
  await input.click();
  await page.keyboard.type(msg);
  await tapRole('button', 'Send');
  const delivered = await visible(msg, 20000);
  step('chat message sent and shown', delivered, msg);
  await page.waitForTimeout(1500);
  await shot('10-chat');

  // 7. Arabic / RTL switch from "More".
  await page.goBack();
  await page.goBack();
  await page.waitForTimeout(800);
  await tapRole('button', 'More').catch(() => {});
  await page.waitForTimeout(800);
  await shot('11-more');
} catch (e) {
  step('unexpected error', false, String(e).split('\n')[0]);
  await shot('99-error').catch(() => {});
} finally {
  const relevant = consoleErrors.filter((e) => !/favicon|Failed to load resource: the server responded with a status of 404/.test(e));
  step('no uncaught page errors', relevant.length === 0, relevant.slice(0, 3).join(' | '));
  await browser.close();
  const failed = results.filter((r) => !r.ok).length;
  console.log(`\n${results.length - failed}/${results.length} checks passed`);
  process.exit(failed ? 1 : 0);
}
