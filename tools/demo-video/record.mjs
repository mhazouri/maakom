// Records the MA'AKOM product demonstration: the citizen app (phone) and the portals, driven like a user, every repaint
// captured with its time. Shot boundaries are written to OUT/marks.json; compose.py turns them into the video.
// Partner systems (insurer, hospital) act through the API off camera – their effect is what the cameras show.
import { chromium, expect } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import {
  BASE, OUT, api, dismissToasts, enableFlutterSemantics, iconButton, flutterButton, flutterText, mark, marks, pointerOverlay, sleep, startCapture, tap, typeInto
} from './lib.mjs';

const CITIZEN_ID = '1000000002'; // Sara Al-Qahtani (citizen.france)
const browser = await chromium.launch();
const captures = [];

async function portalPage(user, url) {
  const ctx = await browser.newContext({ baseURL: BASE, viewport: { width: 1440, height: 900 }, locale: 'en-GB' });
  await ctx.addInitScript(pointerOverlay('mouse'));
  const p = await ctx.newPage();
  await p.goto('/portal/');
  await p.waitForURL(/\/Account\/Login/);
  await p.getByRole('tab', { name: /Username & password/ }).click();
  await p.locator('#UserName').fill(user);
  await p.locator('#Password').fill(process.env.MAAKOM_DEMO_PASSWORD ?? '');
  await p.getByTestId('login-submit').click();
  await p.waitForURL(/\/portal\/(?!welcome)/);
  if (url) await p.goto(url);
  await p.mouse.move(1300, 840);
  return p;
}
/** Taps only when the control is on screen (optional steps). */
async function tapIf(page, locator) {
  if (await locator.isVisible().catch(() => false)) await tap(page, locator);
}
async function slowScroll(page, dy, steps = 12, pause = 55) {
  for (let i = 0; i < steps; i++) { await page.mouse.wheel(0, dy / steps); await sleep(pause); }
}

// ---------------------------------------------------------------------------------------------------------------- setup
const phoneCtx = await browser.newContext({
  baseURL: BASE, viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, locale: 'en-GB',
  geolocation: { latitude: 48.8566, longitude: 2.3522, accuracy: 20 }, permissions: ['geolocation']
});
await phoneCtx.addInitScript(pointerOverlay('touch'));
const phone = await phoneCtx.newPage();

const portal = await portalPage('ops.officer', '/portal/operations');
const gov = await portalPage('governance', '/portal/governance');
const evac = await portalPage('evac.coordinator', '/portal/evacuation');
const ins = await portalPage('insurer.gsi', '/portal/insurance');
const emb = await portalPage('embassy.paris', '/portal/embassy');
const sim = await portalPage('sysadmin', '/portal/simulator');

const ops = await api('ops.officer');
const insurer = await api('insurer.gsi');
const sysadmin = await api('sysadmin');
const citizenApi = await api('citizen.france');

await phone.goto('/citizen/');
await enableFlutterSemantics(phone);
await expect(flutterButton(phone, /English/)).toBeVisible();
await phone.mouse.move(195, 700);
await sleep(1500);

captures.push(['phone', await startCapture(phone, 'phone', { maxWidth: 780, maxHeight: 1688 })]);
for (const [name, p] of [['ops', portal], ['gov', gov], ['evac', evac], ['ins', ins], ['emb', emb], ['sim', sim]]) {
  captures.push([name, await startCapture(p, name, { maxWidth: 1440, maxHeight: 900 })]);
}
await sleep(1200);

let caseId = '';
let reference = '';
try {
  // ------------------------------------------------------------------------------------------- 1 · first run (phone)
  mark('firstrun');
  await Promise.all([
    (async () => {
      await tap(phone, flutterButton(phone, /English/));
      await sleep(600);
      await tap(phone, flutterButton(phone, /^Continue$/));
      await sleep(1400);
      const forward = phone.getByRole('button', { name: /^(Next|Get started|I understand – continue)$/ }).first();
      const signIn = flutterButton(phone, /^Sign in$/);
      for (let i = 0; i < 12 && !(await signIn.isVisible()); i++) {
        if (await forward.isVisible()) { await tap(phone, forward, { steps: 10, pause: 150 }); await sleep(1300); } else await sleep(500);
      }
      await expect(signIn).toBeVisible();
      await sleep(800);
    })(),
    (async () => { await sleep(1500); await slowScroll(portal, 520, 24, 90); })()
  ]);
  mark('firstrun_end');

  // ------------------------------------------------------------------------------------------------- 2 · Nafath
  mark('nafath');
  await tap(phone, flutterButton(phone, /^Sign in$/));
  await phone.waitForURL(/\/Account\/Login/);
  await sleep(1200);
  await typeInto(phone, phone.locator('#NationalId'), CITIZEN_ID, { delay: 110 });
  await sleep(500);
  await tap(phone, phone.getByTestId('nafath-start'));
  await expect(phone.getByTestId('nafath-code')).toHaveText(/\d{2}/);
  await sleep(2200);
  await tap(phone, phone.getByTestId('nafath-approve'));
  await phone.waitForURL(/\/citizen\//);
  await enableFlutterSemantics(phone);
  await expect(flutterButton(phone, /^SOS – request emergency medical help/)).toBeVisible({ timeout: 45_000 });
  await sleep(2200);
  mark('nafath_end');

  // ------------------------------------------------------------------------------------ 3 · coverage + portal → inbox
  mark('coverage');
  await Promise.all([
    (async () => {
      await phone.mouse.move(195, 600, { steps: 8 });
      await slowScroll(phone, 560, 14, 70);
      await sleep(2600);
      await slowScroll(phone, -560, 14, 60);
      await sleep(600);
    })(),
    (async () => {
      await slowScroll(portal, -520, 10, 40);
      await sleep(600);
      await tap(portal, portal.getByRole('link', { name: /Live emergency inbox/ }).first());
      await expect(portal.getByTestId('case-table')).toBeVisible();
      await sleep(1500);
    })()
  ]);
  mark('coverage_end');

  // -------------------------------------------------------------------------------------------------- 4 · SOS
  mark('sos');
  await tap(phone, flutterButton(phone, /^SOS – request emergency medical help/));
  await expect(flutterButton(phone, /^Send emergency request$/)).toBeAttached();
  await sleep(1200);
  const lifeThreat = phone.getByRole('switch', { name: /life-threatening/ }).or(phone.getByRole('checkbox', { name: /life-threatening/ })).first();
  await tap(phone, lifeThreat);
  await sleep(700);
  await tap(phone, phone.getByRole('checkbox', { name: /Heart \/ chest pain/ }).first());
  await sleep(700);
  await phone.mouse.move(195, 600, { steps: 6 });
  await slowScroll(phone, 420, 10, 60);
  await sleep(500);
  await typeInto(phone, phone.getByRole('textbox', { name: /Where are you/ }).or(phone.locator('input[aria-label^="Where are you"]')).first(), 'Hotel Le Marais, room 512', { delay: 55 });
  await sleep(600);
  await tap(phone, flutterButton(phone, /^Send emergency request$/));
  await expect(flutterButton(phone, /^Yes, send now$/)).toBeVisible();
  await sleep(900);
  await tap(phone, flutterButton(phone, /^Yes, send now$/));
  mark('sos_sent');

  // ------------------------------------------------------------------------------------- 5 · received + live inbox
  await expect(flutterText(phone, /Received by/)).toBeVisible({ timeout: 30_000 });
  const heading = phone.getByRole('heading', { name: /^MAK-\d{4}-\d{6}$/ }).first();
  reference = (await heading.getAttribute('aria-label')) || (await heading.innerText()).trim();
  await expect(portal.getByTestId('new-sos-banner')).toContainText(reference, { timeout: 30_000 });
  await sleep(2600);
  await dismissToasts(phone);
  await sleep(800);
  mark('received_end');
  const found = (await ops.get('/api/app/case', { Filter: reference, MaxResultCount: 5 })).items.find((c) => c.referenceNumber === reference);
  caseId = found.id;

  // ---------------------------------------------------------------------------------------------- 6 · open case
  mark('opencase');
  await tap(portal, portal.getByTestId('new-sos-banner').getByRole('button', { name: /Open/ }).or(portal.getByTestId('new-sos-banner').getByRole('link', { name: /Open/ })).first());
  await expect(portal.getByTestId('case-ref')).toHaveText(reference);
  await sleep(2200);
  await Promise.all([
    (async () => { await portal.mouse.move(900, 700, { steps: 10 }); await slowScroll(portal, 430, 14, 70); await sleep(3000); await slowScroll(portal, -430, 10, 50); await sleep(700); })(),
    (async () => { await phone.mouse.move(195, 600, { steps: 6 }); await slowScroll(phone, 620, 14, 60); })()
  ]);
  mark('opencase_end');

  // -------------------------------------------------------------------------------------------- 7 · acknowledge
  mark('ack');
  await tap(portal, portal.getByTestId('action-acknowledge'));
  await expect(portal.getByTestId('case-status')).toContainText(/Acknowledged/);
  await sleep(2800);
  await dismissToasts(phone);
  mark('ack_end');

  // ------------------------------------------------------------------------------------------------- 8 · assign
  mark('assign');
  await tap(portal, portal.getByTestId('action-assign'));
  const dialog = portal.getByTestId('assign-dialog');
  await expect(dialog).toBeVisible();
  await sleep(700);
  const officer = dialog.getByTestId('field-officerUserId');
  const reem = await officer.locator('option', { hasText: /Reem Al-Otaibi/ }).innerText();
  await tap(portal, officer);
  await officer.selectOption({ label: reem });
  await sleep(900);
  await tap(portal, dialog.getByTestId('dialog-submit'));
  await expect(dialog).toBeHidden();
  await sleep(2800);
  await dismissToasts(phone);
  mark('assign_end');

  // ------------------------------------------------------------------------------------------------ 9 · messaging
  mark('chat');
  await tap(portal, portal.getByTestId('tab-communication'));
  await sleep(900);
  await typeInto(portal, portal.getByTestId('chat-input'), 'This is the operations centre. Are you safe? We are arranging admission at the nearest hospital.', { delay: 22 });
  await sleep(400);
  await tap(portal, portal.getByTestId('chat-send'));
  await sleep(1800);
  await dismissToasts(phone);
  await phone.mouse.move(195, 500, { steps: 6 });
  await tap(phone, flutterButton(phone, /Messages/));
  // Chat bubbles are read-only text fields named after the sender.
  await expect(phone.getByRole('textbox', { name: /Reem Al-Otaibi/ }).first()).toBeAttached({ timeout: 20_000 });
  await sleep(1500);
  await dismissToasts(phone);
  await typeInto(phone, phone.getByRole('textbox', { name: /Write a message/ }).or(phone.locator('textarea[aria-label^="Write a message"]')).first(), 'Yes, I am in the hotel lobby with my husband.', { delay: 45 });
  await sleep(400);
  await tap(phone, iconButton(phone, 'Send'));
  await expect(portal.getByTestId('chat-log')).toContainText('hotel lobby', { timeout: 20_000 });
  await sleep(2500);
  mark('chat_end');

  // ------------------------------------------------------- 10 · coverage, insurer, hospital, guarantee of payment
  mark('partners');
  await dismissToasts(phone);
  await tap(phone, iconButton(phone, 'Back'));
  await tap(portal, portal.getByTestId('tab-overview'));
  await sleep(900);
  await tap(portal, portal.getByTestId('action-verifyCoverage'));
  await sleep(2200);
  await ops.post(`/api/app/case-operations/${caseId}/refer-to-insurer`, {});
  await sleep(1800);
  await insurer.post(`/api/app/partner-case/${caseId}/acknowledge-referral`, { externalReference: 'GSI-CLM-24817' });
  await insurer.post(`/api/app/partner-case/${caseId}/accept-referral`, {});
  await sleep(1800);
  const hospitals = await ops.get('/api/app/reference-data/nearby-hospitals', { Latitude: 48.8566, Longitude: 2.3522, RadiusKm: 50, Max: 5 });
  await ops.post(`/api/app/partner-case/${caseId}/select-hospital`, { hospitalId: hospitals[0].id, sendAdmissionRequest: true });
  await sleep(1200);
  await sysadmin.post('/api/app/simulator/simulate-hospital-response', { caseId, action: 'accept' });
  await sleep(1800);
  const gop = await ops.post(`/api/app/partner-case/${caseId}/request-gop`, { requestedAmount: 12000, currency: 'EUR', coveredServices: 'Emergency cardiac care' });
  await sleep(1200);
  await insurer.post(`/api/app/partner-case/${gop.id}/issue-gop`, { approvedAmount: 12000, currency: 'EUR', validityDays: 30 });
  await sleep(3500);
  await dismissToasts(phone);
  mark('partners_end');

  // ------------------------------------------------------------------------------------------------- 11 · timeline
  mark('timeline');
  await tap(portal, portal.getByTestId('tab-timeline'));
  await sleep(1500);
  await portal.mouse.move(900, 700, { steps: 8 });
  await slowScroll(portal, 500, 16, 80);
  await sleep(2500);
  await slowScroll(portal, -500, 10, 40);
  mark('timeline_end');

  // ------------------------------------------------------------------------------- 12 · treatment → closure
  mark('closure');
  await dismissToasts(phone);
  await phone.mouse.move(195, 600, { steps: 6 });
  await slowScroll(phone, 620, 12, 50);
  for (const status of ['Admitted', 'UnderTreatment']) {
    await insurer.put(`/api/app/partner-case/${caseId}/treatment-status`, { status });
    await sleep(1500);
  }
  await insurer.put(`/api/app/partner-case/${caseId}/treatment-status`, { status: 'Discharged', note: 'Treatment completed' });
  await sleep(1500);
  await ops.post(`/api/app/case-operations/${caseId}/resolve`, { summary: 'Treated and discharged; citizen safe.' });
  await sleep(1800);
  await ops.post(`/api/app/case-operations/${caseId}/close`, { reason: 'Completed' });
  await sleep(3000);
  await dismissToasts(phone);
  await sleep(1200);
  mark('closure_end');

  // --------------------------------------------------------------------------------------- montage: governance
  mark('gov');
  await Promise.all([
    (async () => { await gov.reload(); await sleep(2600); await gov.mouse.move(900, 600, { steps: 8 }); await slowScroll(gov, 620, 20, 90); await sleep(2200); })(),
    (async () => { await sleep(800); await dismissToasts(phone); await tapIf(phone, iconButton(phone, 'Back')); await sleep(1500); await tap(phone, phone.getByRole('tab', { name: /Inbox/ })); await sleep(2000); })()
  ]);
  mark('gov_end');

  // ---------------------------------------------------------------------------------------- montage: evacuation
  mark('evac');
  await Promise.all([
    (async () => {
      await evac.reload(); await sleep(2200);
      const card = evac.getByText(/MAK-2026-\d{6}/).first();
      await tap(evac, card);
      await sleep(2500);
      await tapIf(evac, evac.getByTestId('tab-evacuation'));
      await sleep(1500);
      await evac.mouse.move(900, 650, { steps: 6 });
      await slowScroll(evac, 380, 12, 80);
      await sleep(2000);
    })(),
    (async () => { await sleep(600); await tap(phone, phone.getByRole('tab', { name: /My cases/ })); await sleep(1500); })()
  ]);
  mark('evac_end');

  // ------------------------------------------------------------------------------------------- montage: insurer
  mark('ins');
  await ins.reload();
  await sleep(2400);
  await tap(ins, ins.getByRole('link', { name: /GOP register/ }).first());
  await sleep(3200);
  mark('ins_end');

  // ------------------------------------------------------------------------------------------- montage: embassy
  mark('emb');
  await Promise.all([
    (async () => { await emb.reload(); await sleep(2600); await emb.mouse.move(900, 600, { steps: 6 }); await slowScroll(emb, 400, 14, 80); await sleep(1800); })(),
    (async () => {
      await sleep(500);
      await tap(phone, phone.getByRole('tab', { name: /Home/ }));
      await sleep(1200);
      await tap(phone, iconButton(phone, 'Embassy'));
      await sleep(2500);
    })()
  ]);
  mark('emb_end');

  // ----------------------------------------------------------------------------------------- montage: simulator
  mark('sim');
  const abdullah = (await sysadmin.get('/api/app/simulator/citizens')).find((c) => c.userName === 'citizen.demo');
  const card = await (await api('citizen.demo')).get('/api/app/citizen/insurance-card');
  if (card.status === 'Active') await sysadmin.post('/api/app/simulator/trigger-border-event', { citizenId: abdullah.id, direction: 'Arrival', countryCode: 'FR' });
  await sim.reload();
  await sleep(2000);
  await tap(sim, sim.getByRole('option', { name: /Abdullah Al-Harbi/ }).first());
  await sleep(600);
  await tap(sim, sim.getByRole('radio', { name: 'Departure' }));
  await sleep(500);
  await tap(sim, sim.getByRole('button', { name: /Send border event/ }));
  const firstRow = sim.locator('table', { hasText: 'Processing notes' }).locator('tbody tr').first();
  await expect(firstRow).toContainText(/coverage MKC-\d{4}-\d+ activated/, { timeout: 30_000 });
  await firstRow.scrollIntoViewIfNeeded();
  await sim.mouse.move(800, 600, { steps: 8 });
  await sleep(3000);
  mark('sim_end');

  // -------------------------------------------------------------------------------------- montage: offline SOS
  mark('offline');
  await dismissToasts(phone);
  await tapIf(phone, iconButton(phone, 'Back'));
  await sleep(800);
  await portal.goto('/portal/operations/inbox');
  await expect(portal.getByTestId('case-table')).toBeVisible();
  await phoneCtx.setOffline(true);
  await sleep(600);
  await tap(phone, flutterButton(phone, /^SOS – request emergency medical help/));
  await expect(flutterButton(phone, /^Send emergency request$/)).toBeAttached();
  await sleep(900);
  await tap(phone, phone.getByRole('checkbox', { name: /Injury \/ trauma/ }).first());
  await sleep(500);
  await tap(phone, flutterButton(phone, /^Send emergency request$/));
  await tap(phone, flutterButton(phone, /^Yes, send now$/));
  await expect(flutterText(phone, /Saved on this device|Failed – will retry/)).toBeVisible({ timeout: 20_000 });
  await sleep(4500);
  mark('offline_back');
  await phoneCtx.setOffline(false);
  await expect(flutterText(phone, /Received by/)).toBeVisible({ timeout: 75_000 });
  await sleep(3000);
  await dismissToasts(phone);
  await sleep(800);
  mark('offline_end');

  // ------------------------------------------------------------------------------------------- montage: Arabic
  mark('arabic');
  await Promise.all([
    (async () => { await tap(portal, portal.getByTestId('lang-switch')); await sleep(3800); })(),
    (async () => {
      await tapIf(phone, iconButton(phone, 'Back'));
      await sleep(1000);
      await tap(phone, iconButton(phone, 'Language'));
      await sleep(3200);
    })()
  ]);
  mark('arabic_end');
} catch (e) {
  console.error('RECORDING FAILED:', e);
  await phone.screenshot({ path: path.join(OUT, 'failure-phone.png') }).catch(() => {});
  fs.writeFileSync(path.join(OUT, 'failure-phone.aria.txt'), await phone.locator('body').ariaSnapshot().catch((x) => String(x)));
  await portal.screenshot({ path: path.join(OUT, 'failure-portal.png') }).catch(() => {});
  process.exitCode = 1;
} finally {
  for (const [name, c] of captures) console.log(`frames ${name}: ${await c.stop()}`);
  fs.writeFileSync(path.join(OUT, 'marks.json'), JSON.stringify({ marks, reference, caseId }, null, 2));
  // Leave the portal user in English for next time.
  if (await portal.locator('html[dir=rtl], html[lang=ar]').count()) await portal.getByTestId('lang-switch').click().catch(() => {});
  await browser.close();
}
