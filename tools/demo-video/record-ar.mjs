// Short Arabic product demonstration (about 90 s): both apps in Arabic, only the essential actions.
// Same mechanism as record.mjs (screencast capture + marks); shot list in shots-ar.json.
import { chromium, expect } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import {
  BASE, OUT, api, dismissToasts, enableFlutterSemantics, iconButton, flutterButton, flutterText, mark, marks, pointerOverlay, sleep,
  startCapture, tap, typeInto
} from './lib.mjs';

const CITIZEN_ID = '1000000002'; // Sara Al-Qahtani (citizen.france)
const OPEN_CASE = /^فتح الحالة$/;
const browser = await chromium.launch();
const captures = [];

async function portalPage(user, url) {
  const ctx = await browser.newContext({ baseURL: BASE, viewport: { width: 1440, height: 900 }, locale: 'ar-SA' });
  await ctx.addInitScript(() => localStorage.setItem('maakom.portal.lang', 'ar'));
  await ctx.addInitScript(pointerOverlay('mouse'));
  const p = await ctx.newPage();
  await p.goto('/portal/');
  await p.waitForURL(/\/Account\/Login/);
  await p.getByTestId(`demo-staff-${user}`).click(); // opens the password panel and fills the username (any language)
  await p.locator('#Password').fill(process.env.MAAKOM_DEMO_PASSWORD ?? '');
  await p.getByTestId('login-submit').click();
  await p.waitForURL(/\/portal\/(?!welcome)/);
  if (url) await p.goto(url);
  await p.mouse.move(200, 840);
  return p;
}
async function tapIf(page, locator) {
  if (await locator.isVisible().catch(() => false)) await tap(page, locator);
}
async function slowScroll(page, dy, steps = 12, pause = 55) {
  for (let i = 0; i < steps; i++) { await page.mouse.wheel(0, dy / steps); await sleep(pause); }
}

// ---------------------------------------------------------------------------------------------------------------- setup
const phoneCtx = await browser.newContext({
  baseURL: BASE, viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, locale: 'ar-SA',
  geolocation: { latitude: 48.8566, longitude: 2.3522, accuracy: 20 }, permissions: ['geolocation']
});
await phoneCtx.addInitScript(pointerOverlay('touch'));
const phone = await phoneCtx.newPage();
const portal = await portalPage('ops.officer', '/portal/operations');
const gov = await portalPage('governance', '/portal/governance');
const ops = await api('ops.officer');
const insurer = await api('insurer.gsi');
const sysadmin = await api('sysadmin');
const reem = (await ops.get('/api/app/case/officers')).find((o) => o.userName === 'ops.officer');

// First start in Arabic (not filmed): language → onboarding → sign-in screen.
await phone.goto('/citizen/');
await enableFlutterSemantics(phone);
await flutterButton(phone, /العربية/).click();
await flutterButton(phone, /^متابعة$/).click();
const forward = phone.getByRole('button', { name: /^(التالي|ابدأ الآن|فهمت – متابعة)$/ }).first();
const signIn = flutterButton(phone, /^تسجيل الدخول$/);
for (let i = 0; i < 14 && !(await signIn.isVisible()); i++) {
  if (await forward.isVisible()) await forward.click();
  await sleep(700);
}
await expect(signIn).toBeVisible();
await phone.mouse.move(195, 700);
await sleep(1500);

captures.push(['phone', await startCapture(phone, 'phone', { maxWidth: 780, maxHeight: 1688 })]);
captures.push(['ops', await startCapture(portal, 'ops', { maxWidth: 1440, maxHeight: 900 })]);
captures.push(['gov', await startCapture(gov, 'gov', { maxWidth: 1440, maxHeight: 900 })]);
await sleep(1200);

let caseId = '';
let reference = '';
try {
  // ------------------------------------------------------------------------------------------------- Nafath
  mark('nafath');
  await Promise.all([
    (async () => {
      await tap(phone, signIn);
      await phone.waitForURL(/\/Account\/Login/);
      await sleep(900);
      await typeInto(phone, phone.locator('#NationalId'), CITIZEN_ID, { delay: 70 });
      await tap(phone, phone.getByTestId('nafath-start'));
      await expect(phone.getByTestId('nafath-code')).toHaveText(/\d{2}/);
      await sleep(1500);
      await tap(phone, phone.getByTestId('nafath-approve'));
      await phone.waitForURL(/\/citizen\//);
      await enableFlutterSemantics(phone);
      await expect(flutterButton(phone, /^زر الطوارئ/)).toBeVisible({ timeout: 45_000 });
      await sleep(1600);
    })(),
    (async () => { await sleep(1200); await portal.mouse.move(700, 600, { steps: 8 }); await slowScroll(portal, 520, 20, 90); await sleep(1500); await slowScroll(portal, -520, 8, 40); })()
  ]);
  mark('nafath_end');
  await tap(portal, portal.locator('a[href$="/operations/inbox"]').first());
  await expect(portal.getByTestId('case-table')).toBeVisible();
  await sleep(800);

  // ---------------------------------------------------------------------------------------------------- SOS
  mark('sos');
  await tap(phone, flutterButton(phone, /^زر الطوارئ/));
  await expect(flutterButton(phone, /^إرسال طلب الطوارئ$/)).toBeAttached();
  await sleep(900);
  await tap(phone, phone.getByRole('switch', { name: /تهدد الحياة/ }).or(phone.getByRole('checkbox', { name: /تهدد الحياة/ })).first());
  await sleep(500);
  await tap(phone, phone.getByRole('checkbox', { name: /القلب \/ ألم الصدر/ }).first());
  await sleep(500);
  await phone.mouse.move(195, 600, { steps: 6 });
  await slowScroll(phone, 420, 10, 50);
  await typeInto(phone, phone.getByRole('textbox', { name: /أين أنت/ }).first(), 'فندق لو ماريه، غرفة 512', { delay: 45 });
  await sleep(400);
  await tap(phone, flutterButton(phone, /^إرسال طلب الطوارئ$/));
  await expect(flutterButton(phone, /^نعم، أرسل الآن$/)).toBeVisible();
  await sleep(700);
  await tap(phone, flutterButton(phone, /^نعم، أرسل الآن$/));
  mark('sos_sent');

  // ------------------------------------------------------------------------------------- received + live alert
  await expect(flutterText(phone, /تم الاستلام في/)).toBeVisible({ timeout: 30_000 });
  const heading = phone.getByRole('heading', { name: /^MAK-\d{4}-\d{6}$/ }).first();
  reference = (await heading.getAttribute('aria-label')) || (await heading.innerText()).trim();
  await expect(portal.getByTestId('new-sos-banner')).toContainText(reference, { timeout: 30_000 });
  await sleep(2600);
  await dismissToasts(phone, { name: OPEN_CASE });
  mark('received_end');
  caseId = (await ops.get('/api/app/case', { Filter: reference, MaxResultCount: 5 })).items.find((c) => c.referenceNumber === reference).id;

  // ----------------------------------------------------------------------------------------------- open case
  mark('opencase');
  await tap(portal, portal.getByTestId('new-sos-banner').locator('a').first());
  await expect(portal.getByTestId('case-ref')).toHaveText(reference);
  await sleep(1500);
  await Promise.all([
    (async () => { await portal.mouse.move(700, 700, { steps: 8 }); await slowScroll(portal, 430, 12, 60); await sleep(2200); await slowScroll(portal, -430, 8, 40); await sleep(400); })(),
    (async () => { await phone.mouse.move(195, 600, { steps: 6 }); await slowScroll(phone, 620, 12, 50); })()
  ]);
  mark('opencase_end');

  // ------------------------------------------------------------------------------------ acknowledge + assign
  mark('handle');
  await tap(portal, portal.getByTestId('action-acknowledge'));
  await expect(portal.getByTestId('action-acknowledge')).toHaveCount(0);
  await sleep(2200);
  await dismissToasts(phone, { name: OPEN_CASE });
  await tap(portal, portal.getByTestId('action-assign'));
  const dialog = portal.getByTestId('assign-dialog');
  await expect(dialog).toBeVisible();
  await sleep(500);
  const officer = dialog.getByTestId('field-officerUserId');
  await tap(portal, officer);
  await officer.selectOption(reem.userId);
  await sleep(600);
  await tap(portal, dialog.getByTestId('dialog-submit'));
  await expect(dialog).toBeHidden();
  await sleep(2400);
  await dismissToasts(phone, { name: OPEN_CASE });
  mark('handle_end');

  // -------------------------------------------------------------------------------------------------- chat
  mark('chat');
  await tap(portal, portal.getByTestId('tab-communication'));
  await sleep(700);
  await typeInto(portal, portal.getByTestId('chat-input'), 'معك مركز العمليات. هل أنتِ بأمان؟ نرتّب الآن دخولك إلى أقرب مستشفى.', { delay: 18 });
  await tap(portal, portal.getByTestId('chat-send'));
  await sleep(1400);
  await dismissToasts(phone, { name: OPEN_CASE });
  await phone.mouse.move(195, 500, { steps: 6 });
  await tap(phone, flutterButton(phone, /المحادثة/));
  await expect.poll(() => phone.getByRole('textbox').count(), { timeout: 20_000 }).toBeGreaterThanOrEqual(2);
  await sleep(1200);
  await dismissToasts(phone, { name: OPEN_CASE });
  await typeInto(phone, phone.getByRole('textbox', { name: /اكتب رسالة/ }).first(), 'نعم، أنا في بهو الفندق مع زوجي.', { delay: 40 });
  await tap(phone, iconButton(phone, 'إرسال'));
  await expect(portal.getByTestId('chat-log')).toContainText('بهو الفندق', { timeout: 20_000 });
  await sleep(2000);
  mark('chat_end');

  // ------------------------------------------------------------------- coverage, insurer, hospital, guarantee
  mark('partners');
  await dismissToasts(phone, { name: OPEN_CASE });
  await tap(phone, iconButton(phone, 'رجوع'));
  await tap(portal, portal.getByTestId('tab-overview'));
  await sleep(600);
  await tap(portal, portal.getByTestId('action-verifyCoverage'));
  await sleep(1600);
  await ops.post(`/api/app/case-operations/${caseId}/refer-to-insurer`, {});
  await sleep(1200);
  await insurer.post(`/api/app/partner-case/${caseId}/acknowledge-referral`, { externalReference: 'GSI-CLM-24817' });
  await insurer.post(`/api/app/partner-case/${caseId}/accept-referral`, {});
  await sleep(1400);
  const hospitals = await ops.get('/api/app/reference-data/nearby-hospitals', { Latitude: 48.8566, Longitude: 2.3522, RadiusKm: 50, Max: 5 });
  await ops.post(`/api/app/partner-case/${caseId}/select-hospital`, { hospitalId: hospitals[0].id, sendAdmissionRequest: true });
  await sleep(900);
  await sysadmin.post('/api/app/simulator/simulate-hospital-response', { caseId, action: 'accept' });
  await sleep(1400);
  const gop = await ops.post(`/api/app/partner-case/${caseId}/request-gop`, { requestedAmount: 12000, currency: 'EUR', coveredServices: 'Emergency cardiac care' });
  await sleep(900);
  await insurer.post(`/api/app/partner-case/${gop.id}/issue-gop`, { approvedAmount: 12000, currency: 'EUR', validityDays: 30 });
  await sleep(2600);
  await dismissToasts(phone, { name: OPEN_CASE });
  mark('partners_end');

  // ------------------------------------------------------------------------------------------------- closure
  mark('closure');
  await phone.mouse.move(195, 600, { steps: 6 });
  await slowScroll(phone, 620, 10, 45);
  for (const status of ['Admitted', 'UnderTreatment']) {
    await insurer.put(`/api/app/partner-case/${caseId}/treatment-status`, { status });
    await sleep(1000);
  }
  await insurer.put(`/api/app/partner-case/${caseId}/treatment-status`, { status: 'Discharged', note: 'Treatment completed' });
  await sleep(1000);
  await ops.post(`/api/app/case-operations/${caseId}/resolve`, { summary: 'تم العلاج والخروج، والمواطنة بخير.' });
  await sleep(1200);
  await ops.post(`/api/app/case-operations/${caseId}/close`, { reason: 'Completed' });
  await sleep(2500);
  await dismissToasts(phone, { name: OPEN_CASE });
  await sleep(800);
  mark('closure_end');

  // ------------------------------------------------------------------------------------ executive dashboard
  mark('gov');
  await Promise.all([
    (async () => { await gov.reload(); await sleep(2200); await gov.mouse.move(700, 600, { steps: 8 }); await slowScroll(gov, 620, 18, 80); await sleep(1600); })(),
    (async () => {
      await sleep(400);
      await tapIf(phone, iconButton(phone, 'رجوع'));
      await portal.goto('/portal/operations/inbox');
      await expect(portal.getByTestId('case-table')).toBeVisible();
    })()
  ]);
  mark('gov_end');

  // ------------------------------------------------------------------------------------------- offline SOS
  mark('offline');
  await phoneCtx.setOffline(true);
  await sleep(300);
  await tap(phone, flutterButton(phone, /^زر الطوارئ/));
  await expect(flutterButton(phone, /^إرسال طلب الطوارئ$/)).toBeAttached();
  await sleep(700);
  await tap(phone, phone.getByRole('checkbox', { name: /^إصابة$/ }).first());
  await sleep(400);
  await tap(phone, flutterButton(phone, /^إرسال طلب الطوارئ$/));
  await tap(phone, flutterButton(phone, /^نعم، أرسل الآن$/));
  await expect(flutterText(phone, /محفوظ على هذا الجهاز|فشل الإرسال/)).toBeVisible({ timeout: 20_000 });
  await sleep(3500);
  mark('offline_back');
  await phoneCtx.setOffline(false);
  await expect(flutterText(phone, /تم الاستلام في/)).toBeVisible({ timeout: 75_000 });
  await sleep(2800);
  mark('offline_end');
} catch (e) {
  console.error('RECORDING FAILED:', e);
  await phone.screenshot({ path: path.join(OUT, 'failure-phone.png') }).catch(() => {});
  fs.writeFileSync(path.join(OUT, 'failure-phone.aria.txt'), await phone.locator('body').ariaSnapshot().catch((x) => String(x)));
  await portal.screenshot({ path: path.join(OUT, 'failure-portal.png') }).catch(() => {});
  process.exitCode = 1;
} finally {
  for (const [name, c] of captures) console.log(`frames ${name}: ${await c.stop()}`);
  fs.writeFileSync(path.join(OUT, 'marks.json'), JSON.stringify({ marks, reference, caseId }, null, 2));
  await browser.close();
}
