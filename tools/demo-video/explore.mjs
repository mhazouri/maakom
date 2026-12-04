// Exploration pass: walks the story once and saves a screenshot + the on-screen controls at each step (OUT/explore).
import { chromium, expect } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { BASE, OUT, api, describe, enableFlutterSemantics, flutterButton, flutterText, sleep } from './lib.mjs';

const dir = path.join(OUT, 'explore');
fs.mkdirSync(dir, { recursive: true });
let n = 0;
async function shot(page, name) {
  const file = `${String(++n).padStart(2, '0')}-${name}`;
  await page.screenshot({ path: path.join(dir, file + '.png') });
  fs.writeFileSync(path.join(dir, file + '.txt'), (await describe(page)).join('\n'));
  console.log('shot', file);
}

const browser = await chromium.launch();
const phoneCtx = await browser.newContext({
  baseURL: BASE, viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, locale: 'en-GB',
  geolocation: { latitude: 48.8566, longitude: 2.3522, accuracy: 20 }, permissions: ['geolocation']
});
const phone = await phoneCtx.newPage();
const portalCtx = await browser.newContext({ baseURL: BASE, viewport: { width: 1440, height: 900 }, locale: 'en-GB' });
const portal = await portalCtx.newPage();

try {
  // ---- portal sign-in through the demo help (click account → fills the form)
  await portal.goto('/portal/');
  await portal.waitForURL(/\/Account\/Login/);
  await shot(portal, 'portal-login');
  await portal.getByTestId('demo-staff-ops.officer').click();
  await portal.getByTestId('login-submit').click();
  await portal.waitForURL(/\/portal\/(?!welcome)/);
  await sleep(2500);
  await shot(portal, 'portal-dashboard');
  await portal.goto('/portal/operations/inbox');
  await expect(portal.getByTestId('case-table')).toBeVisible();
  await sleep(1500);
  await shot(portal, 'portal-inbox');

  // ---- citizen first run
  await phone.goto('/citizen/');
  await enableFlutterSemantics(phone);
  await shot(phone, 'phone-language');
  await flutterButton(phone, /English/).click();
  await flutterButton(phone, /^Continue$/).click();
  await sleep(800);
  await shot(phone, 'phone-onboarding1');
  const forward = phone.getByRole('button', { name: /^(Next|Get started|I understand – continue)$/ }).first();
  const signIn = flutterButton(phone, /^Sign in$/);
  for (let i = 0; i < 12 && !(await signIn.isVisible()); i++) {
    if (await forward.isVisible()) { await forward.click(); await sleep(900); await shot(phone, `phone-onboarding-step${i}`); }
    else await sleep(700);
  }
  await shot(phone, 'phone-signin');
  await signIn.click();
  await phone.waitForURL(/\/Account\/Login/);
  await sleep(800);
  await shot(phone, 'phone-login-page');
  await phone.locator('#NationalId').fill('1000000002');
  await phone.getByTestId('nafath-start').click();
  await expect(phone.getByTestId('nafath-code')).toHaveText(/\d{2}/);
  await shot(phone, 'phone-nafath-code');
  await phone.getByTestId('nafath-approve').click();
  await phone.waitForURL(/\/citizen\//);
  await enableFlutterSemantics(phone);
  await sleep(2500);
  await shot(phone, 'phone-home');

  // ---- insurance card
  const card = flutterButton(phone, /Digital insurance card/);
  if (await card.isVisible()) { await card.click(); await sleep(1500); await shot(phone, 'phone-insurance-card'); await phone.goBack(); await sleep(1500); }

  // ---- SOS
  await flutterButton(phone, /^SOS – request emergency medical help/).click();
  await sleep(1500);
  await shot(phone, 'phone-sos');
  await phone.mouse.wheel(0, 500);
  await sleep(800);
  await shot(phone, 'phone-sos-scrolled');
  await flutterButton(phone, /^Send emergency request$/).click();
  await sleep(800);
  await shot(phone, 'phone-sos-confirm');
  await flutterButton(phone, /^Yes, send now$/).click();
  await expect(flutterText(phone, /Received by/)).toBeVisible({ timeout: 30_000 });
  await sleep(1200);
  await shot(phone, 'phone-case-received');
  await shot(portal, 'portal-inbox-after-sos');

  // ---- operations acts (API) – what does the citizen see?
  const h = phone.getByRole('heading', { name: /^MAK-\d{4}-\d{6}$/ }).first();
  const ref = (await h.getAttribute('aria-label')) || (await h.innerText()).trim();
  console.log('reference', ref);
  const ops = await api('ops.officer');
  const list = await ops.get('/api/app/case', { Filter: ref, MaxResultCount: 5 });
  const c = list.items.find((x) => x.referenceNumber === ref);
  fs.writeFileSync(path.join(dir, 'case.json'), JSON.stringify({ ref, id: c.id }));
  await portal.goto(`/portal/cases/${c.id}`);
  await sleep(2500);
  await shot(portal, 'portal-case-overview');
  await ops.post(`/api/app/case-operations/${c.id}/acknowledge`);
  await sleep(2500);
  await shot(phone, 'phone-case-acknowledged');
  const officers = await ops.get('/api/app/case/officers');
  const me = officers.find((o) => o.userName === 'ops.officer');
  await ops.post(`/api/app/case-operations/${c.id}/assign`, { officerUserId: me.userId, reason: 'Demo' });
  await ops.post(`/api/app/messaging/${c.id}/send`, { conversationType: 'CitizenOperations', body: 'This is the operations centre. Are you safe? An ambulance is being arranged.', clientMessageId: crypto.randomUUID() });
  await sleep(3000);
  await shot(phone, 'phone-case-assigned-message');
  await phone.mouse.wheel(0, 600);
  await sleep(800);
  await shot(phone, 'phone-case-scrolled');
  await portal.reload();
  await sleep(2500);
  await portal.getByTestId('tab-communication').click();
  await sleep(1500);
  await shot(portal, 'portal-case-communication');
  await portal.getByTestId('tab-timeline').click();
  await sleep(1200);
  await shot(portal, 'portal-case-timeline');

  // ---- citizen chat
  const msgs = flutterButton(phone, /Messages|Operations centre/);
  if (await msgs.isVisible()) { await msgs.click(); await sleep(2000); await shot(phone, 'phone-chat'); }

  // ---- other workspaces (portal as other users, separate contexts)
  for (const [user, url, name] of [
    ['governance', '/portal/governance', 'governance'],
    ['insurer.gsi', '/portal/insurance', 'insurance'],
    ['embassy.paris', '/portal/embassy', 'embassy'],
    ['evac.coordinator', '/portal/evacuation', 'evacuation'],
    ['sysadmin', '/portal/simulator', 'simulator']
  ]) {
    const ctx = await browser.newContext({ baseURL: BASE, viewport: { width: 1440, height: 900 }, locale: 'en-GB' });
    const p = await ctx.newPage();
    await p.goto('/portal/');
    await p.waitForURL(/\/Account\/Login/);
    await p.getByTestId(`demo-staff-${user}`).click();
    await p.getByTestId('login-submit').click();
    await p.waitForURL(/\/portal\/(?!welcome)/);
    await p.goto(url);
    await sleep(3500);
    await shot(p, `ws-${name}`);
    await ctx.close();
  }
} catch (e) {
  console.error('FAILED', e);
  await shot(phone, 'phone-failure').catch(() => {});
  await shot(portal, 'portal-failure').catch(() => {});
  process.exitCode = 1;
} finally {
  await browser.close();
}
