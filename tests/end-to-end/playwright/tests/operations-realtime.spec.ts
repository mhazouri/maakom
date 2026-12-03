import { expect, test } from '@playwright/test';
import { ApiSession, citizenSos, portalSignIn } from './helpers';

test.describe('Scenario 2 (portal part) – a citizen SOS reaches the live inbox and is handled', () => {
  test('new SOS appears in the live inbox without refresh; officer acknowledges and assigns it in the case workspace', async ({ browser }) => {
    const { context, page } = await portalSignIn(browser, 'ops.officer');
    await page.goto('/portal/operations/inbox');
    await expect(page.getByTestId('case-table')).toBeVisible();
    await expect(page.getByTestId('live-status')).toContainText(/Live/);

    // The citizen submits an SOS (same endpoint as the citizen app) while the officer is watching.
    const citizen = await ApiSession.signIn('citizen.france');
    const sos = await citizenSos(citizen, { category: 'Cardiac', description: 'Playwright: chest pain at hotel' });
    expect(sos.referenceNumber).toMatch(/^MAK-\d{4}-\d{6}$/);

    // Pushed over SignalR – no reload.
    const row = page.getByTestId('case-row').filter({ hasText: sos.referenceNumber });
    await expect(row).toBeVisible({ timeout: 30_000 });

    await page.goto(`/portal/cases/${sos.caseId}`);
    await expect(page.getByTestId('case-ref')).toHaveText(sos.referenceNumber);
    await expect(page.getByTestId('case-status')).toContainText(/New/);

    await page.getByTestId('action-acknowledge').click();
    await expect(page.getByTestId('case-status')).toContainText(/Acknowledged/);
    await expect(page.getByTestId('action-acknowledge')).toHaveCount(0);

    await page.getByTestId('action-assign').click();
    const dialog = page.getByTestId('assign-dialog');
    await expect(dialog).toBeVisible();
    const officer = dialog.getByTestId('field-officerUserId');
    await expect(officer.locator('option', { hasText: /Reem Al-Otaibi/ })).toHaveCount(1);
    await officer.selectOption({ label: await officer.locator('option', { hasText: /Reem Al-Otaibi/ }).innerText() });
    await dialog.getByTestId('dialog-submit').click();
    await expect(dialog).toBeHidden();

    // The server is the source of truth: verify the assignment and the citizen-visible timeline.
    const ops = await ApiSession.signIn('ops.officer');
    const detail = await ops.get(`/api/app/case/${sos.caseId}`);
    expect(detail.status).toBe('Assigned');
    expect(detail.assignedOfficerName).toMatch(/Reem Al-Otaibi/);
    const timeline = await citizen.get<any[]>(`/api/app/case/${sos.caseId}/timeline`);
    expect(JSON.stringify(timeline)).toMatch(/Acknowledged|acknowledged/);

    await ops.dispose();
    await citizen.dispose();
    await context.close();
  });
});
