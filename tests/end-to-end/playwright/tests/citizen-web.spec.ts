import { Page, expect, test } from '@playwright/test';
import { ApiSession, NATIONAL_ID, activeBrand, citizenFirstRun, citizenNafathSignIn, escapeRegExp, flutterButton, flutterText } from './helpers';

/** Citizen app (Flutter web build served at /citizen/), driven through its accessibility tree. */
test.describe('Citizen app (Flutter web)', () => {
  test.use({
    viewport: { width: 412, height: 915 },
    locale: 'en-GB',
    geolocation: { latitude: 48.8566, longitude: 2.3522, accuracy: 20 },
    permissions: ['geolocation']
  });

  /** After the server confirmed persistence the app opens the case: "Received by <brand name>" with the reference as heading. */
  async function receivedReference(page: Page, timeout = 30_000): Promise<string> {
    const { nameEn } = await activeBrand(page.request);
    await expect(flutterText(page, new RegExp(`Received by ${escapeRegExp(nameEn)}`))).toBeVisible({ timeout });
    const heading = page.getByRole('heading', { name: /^MAK-\d{4}-\d{6}$/ }).first();
    await expect(heading).toBeVisible();
    return (await heading.getAttribute('aria-label')) ?? (await heading.innerText()).trim();
  }

  async function findCase(session: ApiSession, reference: string) {
    const list = await session.get('/api/app/case', { Filter: reference, MaxResultCount: 5 });
    return (list.items as any[]).find((c) => c.referenceNumber === reference);
  }

  async function openSosAndSend(page: Page) {
    await flutterButton(page, /^SOS – request emergency medical help/).click();
    await expect(flutterButton(page, /^Send emergency request$/)).toBeVisible();
    await flutterButton(page, /^Send emergency request$/).click();
    await expect(flutterText(page, /Send the emergency request now\?/)).toBeVisible();
    await flutterButton(page, /^Yes, send now$/).click();
  }

  test('Scenario 2 (citizen part): Nafath sign-in, active insurance card, SOS confirmed by the server', async ({ page }) => {
    await citizenFirstRun(page);
    await citizenNafathSignIn(page, NATIONAL_ID.france);
    await expect(page).toHaveURL(/\/citizen\/home/);
    await expect(flutterButton(page, /Digital insurance card: Active/)).toBeVisible();
    await expect(flutterText(page, /call local emergency services on 112 first/)).toBeVisible();

    await openSosAndSend(page);
    const reference = await receivedReference(page);
    expect(reference).toMatch(/^MAK-\d{4}-\d{6}$/);

    // The operations centre sees exactly this case, with the browser's location and the citizen's current country.
    const ops = await ApiSession.signIn('ops.officer');
    const summary = await findCase(ops, reference);
    expect(summary, `case ${reference} visible to operations`).toBeTruthy();
    const detail = await ops.get(`/api/app/case/${summary.id}`);
    expect(detail.source).toBe('WebSos');
    expect(detail.countryCode).toBe('FR');
    expect(detail.latitude).toBeCloseTo(48.8566, 2);
    await ops.dispose();
  });

  test('Scenario 7: offline SOS is kept on the device, sent once when the connection returns', async ({ page, context }) => {
    test.setTimeout(150_000);
    const citizen = await ApiSession.signIn('citizen.uk');
    const before = (await citizen.get('/api/app/case', { MaxResultCount: 1 })).totalCount as number;

    await citizenFirstRun(page);
    await citizenNafathSignIn(page, NATIONAL_ID.uk);
    await expect(page).toHaveURL(/\/citizen\/home/);

    await context.setOffline(true);
    await openSosAndSend(page);
    await expect(flutterText(page, /Saved on this device|Failed – will retry/)).toBeVisible();
    await expect(flutterText(page, /NOT yet received by the operations centre|did not reach the operations centre/)).toBeVisible();
    expect((await citizen.get('/api/app/case', { MaxResultCount: 1 })).totalCount).toBe(before);

    await context.setOffline(false);
    const reference = await receivedReference(page, 75_000);
    expect(await findCase(citizen, reference)).toBeTruthy();
    // Retries reuse the same client request id: exactly one new case.
    await expect.poll(async () => (await citizen.get('/api/app/case', { MaxResultCount: 1 })).totalCount, { timeout: 15_000 }).toBe(before + 1);
    await citizen.dispose();
  });
});
