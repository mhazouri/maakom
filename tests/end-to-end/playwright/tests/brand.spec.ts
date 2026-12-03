import { expect, test } from '@playwright/test';
import { activeBrand, citizenFirstRun, enableFlutterSemantics, escapeRegExp, portalSignIn } from './helpers';

/**
 * Brand switch (MAAKOM_BRAND → GET /api/app/branding): every surface renders the brand the API publishes.
 * Run once per brand (see docs/product/BRANDING.md); the expectations are derived from the active brand.
 */
const PRIMARY = { maakum: '#0e1b3d', classic: '#124b3c' } as const;

test.describe('Brand', () => {
  test('server pages (landing, sign-in) render the configured brand: attribute, logo, name, favicon', async ({ page, request }) => {
    const b = await activeBrand(request);
    await page.goto('/');
    await expect(page.locator('html')).toHaveAttribute('data-brand', b.brand);
    await expect(page.getByTestId('brand-name')).toHaveText(`${b.nameEn} · ${b.nameAr}`);
    await expect(page).toHaveTitle(new RegExp(`${escapeRegExp(b.nameEn)}$`));
    const favicon = await page.locator('link[rel="icon"]').getAttribute('href');
    expect(favicon).toBe(`/branding/${b.brand}/favicon.svg`);
    expect((await request.get(favicon!)).status()).toBe(200);
    if (b.brand === 'maakum') await expect(page.getByTestId('brand-logo')).toBeVisible();
    else await expect(page.locator('.brand-mark')).toBeVisible();

    await page.goto('/portal/');
    await page.waitForURL(/\/Account\/Login/);
    await expect(page.locator('html')).toHaveAttribute('data-brand', b.brand);
    await expect(page.getByRole('heading', { level: 1 })).toContainText(b.nameEn);
    const primary = await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--primary').trim().toLowerCase());
    expect(primary).toBe(PRIMARY[b.brand]);
  });

  test('portal applies the brand before rendering: tokens, sidebar logo and name, tab title', async ({ browser, request }) => {
    const b = await activeBrand(request);
    const { context, page } = await portalSignIn(browser, 'ops.officer');
    await expect(page.locator('html')).toHaveAttribute('data-brand', b.brand);
    const primary = await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--mk-primary').trim().toLowerCase());
    expect(primary).toBe(PRIMARY[b.brand]);
    await expect(page.getByTestId('brand-name')).toContainText(b.nameEn);
    await expect(page).toHaveTitle(new RegExp(`· ${escapeRegExp(b.nameEn)}$`));
    if (b.brand === 'maakum') await expect(page.locator('.sidenav [data-testid="brand-logo"]')).toBeVisible();
    const favicon = await page.locator('link[rel="icon"]').getAttribute('href');
    expect((await page.request.get(new URL(favicon!, page.url()).toString())).status()).toBe(200);
    await context.close();
  });

  test('citizen app reads the brand at start-up, remembers it and names itself accordingly', async ({ browser, request }) => {
    const b = await activeBrand(request);
    const context = await browser.newContext({ locale: 'en-GB', viewport: { width: 412, height: 915 } });
    const page = await context.newPage();
    await citizenFirstRun(page);
    await expect(page).toHaveTitle(new RegExp(escapeRegExp(b.nameEn)));
    expect(await page.evaluate(() => localStorage.getItem('flutter.maakom.brand'))).toBe(JSON.stringify(b.brand));
    // A reload paints the remembered brand before Flutter starts (no flash of the other brand).
    await page.reload();
    await expect(page.locator('html')).toHaveAttribute('data-brand', b.brand);
    await enableFlutterSemantics(page);
    await context.close();
  });
});
