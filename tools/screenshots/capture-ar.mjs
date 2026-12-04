// Arabic screenshots of the citizen app (phone, 3x) and the portals (2x) for presentations.
// Drives one realistic case through its whole life so every screen shows meaningful synthetic data.
// Output: OUT/raw/mobile/*.png, OUT/raw/portal/*.png and OUT/captions.json (Arabic + English title per screenshot).
import { chromium, expect } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';
import { BASE, OUT, api, dismissToasts, enableFlutterSemantics, flutterButton, flutterText, iconButton, sleep } from '../demo-video/lib.mjs';

const OPEN_CASE = /^فتح الحالة$/;
const captions = [];
const browser = await chromium.launch();
for (const g of ['mobile', 'portal']) fs.mkdirSync(path.join(OUT, 'raw', g), { recursive: true });

async function shot(page, group, name, ar, en, { settle = 900 } = {}) {
  await sleep(settle);
  const file = `${String(captions.filter((c) => c.group === group).length + 1).padStart(2, '0')}-${name}.png`;
  await page.screenshot({ path: path.join(OUT, 'raw', group, file) });
  captions.push({ group, file, ar, en });
  console.log(`${group}/${file}`);
}
async function mapReady(page) {
  await expect.poll(() => page.locator('.leaflet-tile-loaded').count(), { timeout: 15_000 }).toBeGreaterThan(0).catch(() => {});
  await sleep(1200);
}
async function portalPage(user, url) {
  const ctx = await browser.newContext({ baseURL: BASE, viewport: { width: 1440, height: 900 }, deviceScaleFactor: 2, locale: 'ar-SA' });
  await ctx.addInitScript(() => localStorage.setItem('maakom.portal.lang', 'ar'));
  const p = await ctx.newPage();
  await p.goto('/portal/');
  await p.waitForURL(/\/Account\/Login/);
  await p.getByTestId(`demo-staff-${user}`).click();
  await p.locator('#Password').fill(process.env.MAAKOM_DEMO_PASSWORD ?? '');
  await p.getByTestId('login-submit').click();
  await p.waitForURL(/\/portal\/(?!welcome)/);
  if (url) await p.goto(url);
  return p;
}
async function scroll(page, dy) { await page.mouse.move(700, 500); await page.mouse.wheel(0, dy); await sleep(700); }

const ops = await api('ops.officer');
const insurer = await api('insurer.gsi');
const sysadmin = await api('sysadmin');
const citizen = await api('citizen.france');

try {
  // ======================================================================================== portal sign-in page
  {
    const ctx = await browser.newContext({ baseURL: BASE, viewport: { width: 1440, height: 900 }, deviceScaleFactor: 2, locale: 'ar-SA' });
    await ctx.addInitScript(() => localStorage.setItem('maakom.portal.lang', 'ar'));
    const p = await ctx.newPage();
    await p.goto('/portal/');
    await p.waitForURL(/\/Account\/Login/);
    await shot(p, 'portal', 'signin', 'تسجيل الدخول إلى البوابات', 'Portal sign-in');
    await ctx.close();
  }
  const portal = await portalPage('ops.officer', '/portal/operations');
  await mapReady(portal);
  await shot(portal, 'portal', 'operations-dashboard', 'لوحة مركز العمليات الوطني', 'Operations dashboard');
  await scroll(portal, 470);
  await mapReady(portal);
  await shot(portal, 'portal', 'operations-map', 'خريطة الحالات النشطة', 'Active cases map');
  await portal.goto('/portal/operations/inbox');
  await expect(portal.getByTestId('case-table')).toBeVisible();

  // ======================================================================================== citizen app: first run
  const phoneCtx = await browser.newContext({
    baseURL: BASE, viewport: { width: 390, height: 844 }, deviceScaleFactor: 3, locale: 'ar-SA',
    geolocation: { latitude: 48.8566, longitude: 2.3522, accuracy: 20 }, permissions: ['geolocation']
  });
  const phone = await phoneCtx.newPage();
  await phone.goto('/citizen/');
  await enableFlutterSemantics(phone);
  await shot(phone, 'mobile', 'language', 'اختيار اللغة', 'Choose the language', { settle: 1500 });
  await flutterButton(phone, /العربية/).click();
  await sleep(500);
  await flutterButton(phone, /^متابعة$/).click();
  const forward = phone.getByRole('button', { name: /^(التالي|ابدأ الآن|فهمت – متابعة)$/ }).first();
  const signIn = flutterButton(phone, /^تسجيل الدخول$/);
  const onboardingTitles = [
    ['onboarding-1', 'تعريف بالتطبيق', 'Onboarding'],
    ['onboarding-2', 'تعريف بالتطبيق', 'Onboarding'],
    ['onboarding-3', 'تعريف بالتطبيق', 'Onboarding'],
    ['privacy', 'الخصوصية والموافقة', 'Privacy and consent']
  ];
  for (let i = 0; i < 12 && !(await signIn.isVisible()); i++) {
    const t = onboardingTitles.shift();
    if (t) await shot(phone, 'mobile', t[0], t[1], t[2], { settle: 1200 });
    if (await forward.isVisible()) await forward.click();
    await sleep(900);
  }
  await shot(phone, 'mobile', 'welcome-signin', 'شاشة الدخول', 'Sign-in screen');
  await signIn.click();
  await phone.waitForURL(/\/Account\/Login/);
  await phone.locator('#NationalId').fill('1000000002');
  await shot(phone, 'mobile', 'nafath-id', 'الدخول عبر نفاذ (محاكاة) برقم الهوية الوطنية', 'Nafath sign-in (simulated) with the national ID');
  await phone.getByTestId('nafath-start').click();
  await expect(phone.getByTestId('nafath-code')).toHaveText(/\d{2}/);
  await shot(phone, 'mobile', 'nafath-code', 'رقم التحقق في نفاذ', 'Nafath verification number');
  await phone.getByTestId('nafath-approve').click();
  await phone.waitForURL(/\/citizen\//);
  await enableFlutterSemantics(phone);
  await expect(flutterButton(phone, /^زر الطوارئ/)).toBeVisible({ timeout: 45_000 });
  await shot(phone, 'mobile', 'home', 'الشاشة الرئيسية وزر الطوارئ', 'Home screen and SOS button', { settle: 2500 });
  await phone.mouse.move(195, 600);
  await phone.mouse.wheel(0, 560);
  await shot(phone, 'mobile', 'insurance-card', 'بطاقة التأمين الرقمية (سارية)', 'Digital insurance card (active)', { settle: 1200 });
  await phone.mouse.wheel(0, -560);
  await sleep(600);

  // ============================================================================================== SOS
  await flutterButton(phone, /^زر الطوارئ/).click();
  await expect(flutterButton(phone, /^إرسال طلب الطوارئ$/)).toBeAttached();
  await phone.getByRole('switch', { name: /تهدد الحياة/ }).or(phone.getByRole('checkbox', { name: /تهدد الحياة/ })).first().click();
  await phone.getByRole('checkbox', { name: /القلب \/ ألم الصدر/ }).first().click();
  await shot(phone, 'mobile', 'sos-form', 'طلب الطوارئ: الخطورة ونوع الحالة', 'SOS request: severity and type', { settle: 1200 });
  await phone.mouse.move(195, 600);
  await phone.mouse.wheel(0, 420);
  await sleep(500);
  // Flutter text fields need real key input (a direct fill is not picked up by the app).
  const place = phone.getByRole('textbox', { name: /أين أنت/ }).first();
  await place.click();
  await place.pressSequentially('فندق لو ماريه، غرفة 512', { delay: 30 });
  await shot(phone, 'mobile', 'sos-location', 'طلب الطوارئ: الموقع الجغرافي ووصف المكان', 'SOS request: GPS location and place');
  await flutterButton(phone, /^إرسال طلب الطوارئ$/).click();
  await expect(flutterButton(phone, /^نعم، أرسل الآن$/)).toBeVisible();
  await shot(phone, 'mobile', 'sos-confirm', 'تأكيد إرسال طلب الطوارئ', 'Confirm the emergency request');
  await flutterButton(phone, /^نعم، أرسل الآن$/).click();
  await expect(flutterText(phone, /تم الاستلام في/)).toBeVisible({ timeout: 30_000 });
  const heading = phone.getByRole('heading', { name: /^MAK-\d{4}-\d{6}$/ }).first();
  const reference = (await heading.getAttribute('aria-label')) || (await heading.innerText()).trim();
  await expect(portal.getByTestId('new-sos-banner')).toContainText(reference, { timeout: 30_000 });
  await shot(portal, 'portal', 'inbox-new-sos', 'صندوق الطوارئ المباشر: وصول طلب جديد لحظياً', 'Live emergency inbox: a new SOS arrives in real time', { settle: 1500 });
  await dismissToasts(phone, { name: OPEN_CASE });
  await shot(phone, 'mobile', 'sos-received', 'تم استلام الطلب ورقمه المرجعي', 'Request received, with its reference number');
  const caseId = (await ops.get('/api/app/case', { Filter: reference, MaxResultCount: 5 })).items.find((c) => c.referenceNumber === reference).id;

  // ============================================================================ officer: acknowledge + assign
  await portal.getByTestId('new-sos-banner').locator('a').first().click();
  await expect(portal.getByTestId('case-ref')).toHaveText(reference);
  await mapReady(portal);
  await shot(portal, 'portal', 'case-new', 'مساحة عمل الحالة: طلب جديد حرج', 'Case workspace: a new critical request');
  await portal.getByTestId('action-acknowledge').click();
  await expect(portal.getByTestId('action-acknowledge')).toHaveCount(0);
  await portal.getByTestId('action-assign').click();
  const dialog = portal.getByTestId('assign-dialog');
  await expect(dialog).toBeVisible();
  const reem = (await ops.get('/api/app/case/officers')).find((o) => o.userName === 'ops.officer');
  await dialog.getByTestId('field-officerUserId').selectOption(reem.userId);
  await shot(portal, 'portal', 'assign-dialog', 'إسناد الحالة إلى موظف مختص', 'Assign the case to an officer');
  await dialog.getByTestId('dialog-submit').click();
  await expect(dialog).toBeHidden();

  // ============================================================================================== chat
  await portal.getByTestId('tab-communication').click();
  await portal.getByTestId('chat-input').fill('معك مركز العمليات. هل أنتِ بأمان؟ نرتّب الآن دخولك إلى أقرب مستشفى.');
  await portal.getByTestId('chat-send').click();
  await sleep(2000);
  await dismissToasts(phone, { name: OPEN_CASE });
  await phone.mouse.move(195, 600);
  await phone.mouse.wheel(0, 620);
  await shot(phone, 'mobile', 'case-progress', 'متابعة مراحل الحالة لحظياً', 'Case progress, live', { settle: 1500 });
  await flutterButton(phone, /المحادثة/).click();
  await expect.poll(() => phone.getByRole('textbox').count(), { timeout: 20_000 }).toBeGreaterThanOrEqual(2);
  await dismissToasts(phone, { name: OPEN_CASE });
  const reply = phone.getByRole('textbox', { name: /اكتب رسالة/ }).first();
  await reply.click();
  await reply.pressSequentially('نعم، أنا في بهو الفندق مع زوجي.', { delay: 30 });
  await iconButton(phone, 'إرسال').click();
  await expect(portal.getByTestId('chat-log')).toContainText('بهو الفندق', { timeout: 20_000 });
  await shot(phone, 'mobile', 'chat', 'المحادثة مع مركز العمليات', 'Chat with the operations centre', { settle: 1500 });
  await shot(portal, 'portal', 'case-communication', 'التواصل مع المواطن داخل الحالة', 'Communication with the citizen inside the case');
  await dismissToasts(phone, { name: OPEN_CASE });
  await iconButton(phone, 'رجوع').click();

  // ================================================================= partners: coverage, insurer, hospital, GOP
  await ops.post(`/api/app/case-operations/${caseId}/verify-coverage`);
  await ops.post(`/api/app/case-operations/${caseId}/refer-to-insurer`, {});
  await insurer.post(`/api/app/partner-case/${caseId}/acknowledge-referral`, { externalReference: 'GSI-CLM-24817' });
  await insurer.post(`/api/app/partner-case/${caseId}/accept-referral`, {});
  const hospitals = await ops.get('/api/app/reference-data/nearby-hospitals', { Latitude: 48.8566, Longitude: 2.3522, RadiusKm: 50, Max: 5 });
  await ops.post(`/api/app/partner-case/${caseId}/select-hospital`, { hospitalId: hospitals[0].id, sendAdmissionRequest: true });
  await sysadmin.post('/api/app/simulator/simulate-hospital-response', { caseId, action: 'accept' });
  const gop = await ops.post(`/api/app/partner-case/${caseId}/request-gop`, { requestedAmount: 12000, currency: 'EUR', coveredServices: 'Emergency cardiac care' });
  await insurer.post(`/api/app/partner-case/${gop.id}/issue-gop`, { approvedAmount: 12000, currency: 'EUR', validityDays: 30 });
  await insurer.put(`/api/app/partner-case/${caseId}/treatment-status`, { status: 'Admitted' });
  await sleep(2500);
  await portal.reload();
  await expect(portal.getByTestId('case-ref')).toHaveText(reference);
  await mapReady(portal);
  await shot(portal, 'portal', 'case-overview', 'مساحة عمل الحالة: التغطية والإحالة وخطاب الضمان والعلاج', 'Case workspace: coverage, referral, guarantee and treatment');
  await portal.getByTestId('tab-timeline').click();
  await shot(portal, 'portal', 'case-timeline', 'السجل الزمني الكامل للحالة', 'Complete case timeline', { settle: 1500 });
  await portal.getByTestId('tab-documents').click();
  await shot(portal, 'portal', 'case-documents', 'مستندات الحالة وخطاب ضمان الدفع', 'Case documents and guarantee of payment', { settle: 1500 });
  await portal.getByTestId('tab-sla').click();
  await shot(portal, 'portal', 'case-sla-audit', 'مستويات الخدمة وسجل التدقيق', 'Service levels and audit trail', { settle: 1500 });
  await dismissToasts(phone, { name: OPEN_CASE });
  await phone.mouse.move(195, 600);
  await phone.mouse.wheel(0, -2000);
  await sleep(500);
  await shot(phone, 'mobile', 'case-in-treatment', 'الحالة قيد المعالجة: قبول المستشفى وإصدار خطاب الضمان', 'Case in treatment: hospital accepted, guarantee issued', { settle: 1200 });

  // ============================================================================================ closure
  await insurer.put(`/api/app/partner-case/${caseId}/treatment-status`, { status: 'UnderTreatment' });
  await insurer.put(`/api/app/partner-case/${caseId}/treatment-status`, { status: 'Discharged', note: 'Treatment completed' });
  await ops.post(`/api/app/case-operations/${caseId}/resolve`, { summary: 'تم العلاج والخروج، والمواطنة بخير.' });
  await ops.post(`/api/app/case-operations/${caseId}/close`, { reason: 'Completed' });
  await sleep(2500);
  await dismissToasts(phone, { name: OPEN_CASE });
  await phone.mouse.move(195, 600);
  await phone.mouse.wheel(0, 620);
  await shot(phone, 'mobile', 'case-closed', 'إغلاق الحالة بعد العلاج والخروج', 'Case closed after treatment and discharge', { settle: 1500 });

  // ======================================================================================== app navigation
  await iconButton(phone, 'رجوع').click();
  await sleep(800);
  await phone.getByRole('tab', { name: /حالاتي/ }).click();
  await shot(phone, 'mobile', 'my-cases', 'حالاتي', 'My cases', { settle: 1500 });
  await phone.getByRole('tab', { name: /الإشعارات/ }).click();
  await shot(phone, 'mobile', 'notifications', 'الإشعارات', 'Notifications', { settle: 1500 });
  await phone.getByRole('tab', { name: /الرئيسية/ }).click();
  await sleep(800);
  await iconButton(phone, 'سفارة').click().catch(async () => { await flutterButton(phone, /سفارة/).click(); });
  await shot(phone, 'mobile', 'embassy', 'بيانات السفارة والقنصلية', 'Embassy and consulate details', { settle: 1500 });
  await iconButton(phone, 'رجوع').click();
  await sleep(800);
  await phone.getByRole('tab', { name: /المزيد/ }).click();
  await shot(phone, 'mobile', 'more', 'المزيد: الملف الشخصي والإعدادات', 'More: profile and settings', { settle: 1500 });
  await phone.getByRole('tab', { name: /الرئيسية/ }).click();
  await sleep(800);

  // ================================================================================== crash detection (simulated)
  await citizen.post('/api/app/citizen/set-crash-detection-consent', { consent: true });
  const sara = (await sysadmin.get('/api/app/simulator/citizens')).find((c) => c.userName === 'citizen.france');
  const crash = await sysadmin.post('/api/app/simulator/trigger-crash', { citizenId: sara.id, latitude: 48.8566, longitude: 2.3522, countryCode: 'FR' });
  // The app pushes its crash screen (no address change): detect it by its title.
  if (await flutterText(phone, /تم رصد حادث محتمل/).isVisible({ timeout: 20_000 }).catch(() => false) ||
      await flutterText(phone, /تم رصد حادث محتمل/).waitFor({ timeout: 20_000 }).then(() => true).catch(() => false)) {
    await shot(phone, 'mobile', 'crash-detected', 'رصد حادث محتمل (محاكاة) والعد التنازلي قبل طلب المساعدة', 'Possible accident detected (simulated), countdown before help is requested', { settle: 1800 });
  } else console.log('crash screen not shown – skipped');
  await citizen.post(`/api/app/crash-event/${crash.id}/cancel`).catch(() => {});
  await sleep(1000);
  await phone.goto('/citizen/home');
  await enableFlutterSemantics(phone);
  await expect(flutterButton(phone, /^زر الطوارئ/)).toBeVisible({ timeout: 30_000 });

  // ======================================================================================== offline SOS
  await phoneCtx.setOffline(true);
  await flutterButton(phone, /^زر الطوارئ/).click();
  await expect(flutterButton(phone, /^إرسال طلب الطوارئ$/)).toBeAttached();
  await phone.getByRole('checkbox', { name: /^إصابة$/ }).first().click();
  await flutterButton(phone, /^إرسال طلب الطوارئ$/).click();
  await flutterButton(phone, /^نعم، أرسل الآن$/).click();
  // Offline, the app goes straight to automatic retries ("will retry … sent as soon as connected").
  await flutterText(phone, /محفوظ على هذا الجهاز|فشل الإرسال/).waitFor({ timeout: 20_000 });
  await shot(phone, 'mobile', 'offline-sos', 'طلب طوارئ دون اتصال: يُحفظ ويُعاد إرساله تلقائياً حتى يصل', 'SOS without a connection: kept and retried automatically until it arrives', { settle: 250 });
  await phoneCtx.setOffline(false);
  await expect(flutterText(phone, /تم الاستلام في/)).toBeVisible({ timeout: 75_000 });

  // ======================================================================================== other workspaces
  const evac = await portalPage('evac.coordinator', '/portal/evacuation');
  await shot(evac, 'portal', 'evacuation-board', 'لوحة الإخلاء الطبي حسب المرحلة', 'Medical evacuation board by stage', { settle: 2500 });
  await evac.getByText(/MAK-2026-\d{6}/).first().click();
  await expect(evac.getByTestId('case-ref')).toBeVisible();
  await evac.getByTestId('tab-evacuation').click();
  await sleep(1200);
  await scroll(evac, 300);
  await shot(evac, 'portal', 'evacuation-stages', 'مراحل الإخلاء الطبي: الموافقة الطبية والمالية والنقل', 'Evacuation stages: clinical and financial approval, transport', { settle: 1500 });

  const ins = await portalPage('insurer.gsi', '/portal/insurance');
  await shot(ins, 'portal', 'insurer-dashboard', 'بوابة شركة التأمين', 'Insurer workspace', { settle: 2500 });
  await ins.goto('/portal/insurance/gops');
  await shot(ins, 'portal', 'insurer-gop-register', 'سجل خطابات ضمان الدفع', 'Guarantee of payment register', { settle: 2500 });

  const emb = await portalPage('embassy.paris', '/portal/embassy');
  await shot(emb, 'portal', 'embassy-dashboard', 'بوابة السفارة', 'Embassy workspace', { settle: 2500 });
  await emb.goto('/portal/embassy/cases');
  await shot(emb, 'portal', 'embassy-cases', 'حالات المواطنين في نطاق السفارة', 'Citizen cases in the embassy jurisdiction', { settle: 2500 });

  const gov = await portalPage('governance', '/portal/governance');
  await shot(gov, 'portal', 'executive-dashboard', 'لوحة القيادة التنفيذية', 'Executive dashboard', { settle: 3000 });
  await scroll(gov, 620);
  await shot(gov, 'portal', 'executive-charts', 'مؤشرات حسب الدولة وشركة التأمين', 'Indicators by country and insurer', { settle: 1500 });
  await gov.goto('/portal/governance/reports');
  await shot(gov, 'portal', 'reports', 'التقارير', 'Reports', { settle: 2500 });

  const admin = await portalPage('sysadmin', '/portal/simulator');
  await shot(admin, 'portal', 'integration-simulator', 'محاكي التكامل مع الأنظمة الخارجية', 'Integration simulator', { settle: 2500 });
  await admin.goto('/portal/admin/permissions');
  await shot(admin, 'portal', 'permission-matrix', 'مصفوفة الصلاحيات حسب الدور', 'Permission matrix by role', { settle: 2500 });
  await admin.goto('/portal/admin/sla');
  await shot(admin, 'portal', 'sla-policies', 'سياسات مستوى الخدمة', 'Service-level policies', { settle: 2500 });
} catch (e) {
  console.error('CAPTURE FAILED:', e);
  process.exitCode = 1;
} finally {
  fs.writeFileSync(path.join(OUT, 'captions.json'), JSON.stringify(captions, null, 2));
  await browser.close();
}
