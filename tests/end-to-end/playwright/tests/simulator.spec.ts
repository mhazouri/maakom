import { expect, test } from '@playwright/test';
import { ApiSession, portalSignIn } from './helpers';

test.describe('Scenario 1 (simulator part) – border event through the integration simulator UI', () => {
  test('sysadmin sends a signed border departure; it is processed and the citizen coverage becomes active', async ({ browser }) => {
    const sim = await ApiSession.signIn('sysadmin');
    const citizen = await ApiSession.signIn('citizen.demo');
    const abdullah = (await sim.get<any[]>('/api/app/simulator/citizens')).find((c) => c.userName === 'citizen.demo');
    expect(abdullah).toBeTruthy();
    // Re-runs: return home first (an arrival closes the trip; coverage then runs out after the grace period).
    const cardBefore = await citizen.get('/api/app/citizen/insurance-card');
    if (cardBefore.status === 'Active') {
      await sim.post('/api/app/simulator/trigger-border-event', { citizenId: abdullah.id, direction: 'Arrival', countryCode: 'FR' });
    }

    const { context, page } = await portalSignIn(browser, 'sysadmin');
    await page.goto('/portal/simulator');
    await expect(page.getByRole('heading', { name: 'Integration simulator' })).toBeVisible();
    await expect(page.getByText('Reachable')).toBeVisible();

    await page.getByRole('option', { name: /Abdullah Al-Harbi/ }).first().click();
    await expect(page.getByText(/Selected citizen:\s*Abdullah Al-Harbi/)).toBeVisible();
    await page.getByRole('radio', { name: 'Departure' }).check();
    await page.getByRole('button', { name: /Send border event/ }).click();

    // The received-events table shows the new departure as processed with an activated coverage certificate.
    const firstRow = page.locator('table', { hasText: 'Processing notes' }).locator('tbody tr').first();
    await expect(firstRow).toContainText('Departure', { timeout: 30_000 });
    await expect(firstRow).toContainText('Processed');
    await expect(firstRow).toContainText(/coverage MKC-\d{4}-\d+ activated/);
    const certificate = /(MKC-\d{4}-\d+) activated/.exec(await firstRow.innerText())![1];
    expect(certificate).not.toBe(cardBefore.certificateNumber);

    // Server truth – the same call the citizen app's insurance card makes: the new certificate is the active one.
    await expect.poll(async () => (await citizen.get('/api/app/citizen/insurance-card')).certificateNumber, { timeout: 30_000 }).toBe(certificate);
    const card = await citizen.get('/api/app/citizen/insurance-card');
    expect(card.status).toBe('Active');
    expect(card.destinationCountryCode).toBe('FR');

    await citizen.dispose();
    await sim.dispose();
    await context.close();
  });
});
