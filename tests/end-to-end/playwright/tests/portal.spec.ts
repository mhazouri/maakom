import { expect, test } from '@playwright/test';
import { ApiSession, citizenSos, portalSignIn } from './helpers';

test.describe('Administrative portals – sign-in, workspaces and resource isolation', () => {
  test('unknown account is refused on the sign-in page', async ({ page }) => {
    await page.goto('/portal/');
    await page.waitForURL(/\/Account\/Login/);
    await page.getByRole('tab', { name: /Username & password/ }).click();
    await page.locator('#UserName').fill('no.such.user');
    await page.locator('#Password').fill('not-the-demo-value');
    await page.getByTestId('login-submit').click();
    await expect(page.getByRole('alert')).toBeVisible();
    await expect(page).toHaveURL(/\/Account\/Login/);
  });

  test('operations officer lands on the operations dashboard with live KPIs and operations navigation only', async ({ browser }) => {
    const { context, page } = await portalSignIn(browser, 'ops.officer');
    await expect(page).toHaveURL(/\/portal\/operations$/);
    await expect(page.getByTestId('ops-kpis')).toBeVisible();
    await expect(page.getByTestId('kpi-new')).toContainText(/\d/);
    await expect(page.getByTestId('nav--operations-inbox')).toBeVisible();
    await expect(page.getByTestId('live-status')).toContainText(/Live/);
    // Administration and insurer workspaces are not offered to an operations officer.
    await expect(page.locator('[data-testid^="nav--admin"]')).toHaveCount(0);
    await expect(page.getByTestId('nav--insurance')).toHaveCount(0);
    await context.close();
  });

  test('insurer sees only its workspace and gets "not found" for a case of another insurer', async ({ browser }) => {
    // A brand-new case that has not been referred to any insurer is outside insurer.gsi's scope.
    const citizen = await ApiSession.signIn('citizen.france');
    const sos = await citizenSos(citizen);
    await citizen.dispose();

    const { context, page } = await portalSignIn(browser, 'insurer.gsi');
    await expect(page).toHaveURL(/\/portal\/insurance/);
    await expect(page.getByTestId('insurance-kpis')).toBeVisible();
    await expect(page.getByTestId('nav--operations-inbox')).toHaveCount(0);

    await page.goto(`/portal/cases/${sos.caseId}`);
    await expect(page.getByTestId('case-not-found')).toBeVisible();
    await expect(page.getByTestId('case-header')).toHaveCount(0);
    await context.close();
  });

  test('governance workspace shows aggregated KPIs and SLA compliance', async ({ browser }) => {
    const { context, page } = await portalSignIn(browser, 'governance');
    await expect(page).toHaveURL(/\/portal\/governance/);
    await expect(page.getByTestId('gov-kpis')).toBeVisible();
    await expect(page.getByTestId('kpi-total')).toContainText(/\d/);
    await expect(page.getByTestId('sla-compliance')).toBeVisible();
    await expect(page.getByTestId('gov-pdf')).toBeVisible();
    await context.close();
  });

  test('Arabic switch renders the portal right-to-left', async ({ browser }) => {
    const { context, page } = await portalSignIn(browser, 'ops.officer');
    await page.getByTestId('lang-switch').click();
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await expect(page.locator('html')).toHaveAttribute('lang', 'ar');
    await page.getByTestId('lang-switch').click();
    await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
    await context.close();
  });
});
