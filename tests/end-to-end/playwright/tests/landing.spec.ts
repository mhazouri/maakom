import { expect, test } from '@playwright/test';
import { demoCredential } from './helpers';

test.describe('Evaluation landing page and platform surface', () => {
  test('landing page states the demonstration status and links every application', async ({ page }) => {
    await page.goto('/');
    await expect(page.getByText(/All people, insurers, hospitals and cases are synthetic/)).toBeVisible();
    await expect(page.getByText(/No government endorsement or active insurance coverage is implied/)).toBeVisible();
    await expect(page.getByTestId('link-portal')).toHaveAttribute('href', /\/portal\/?$/);
    await expect(page.getByTestId('link-citizen')).toHaveAttribute('href', /\/citizen\/?$/);
    await expect(page.getByTestId('link-simulator')).toHaveAttribute('href', /\/simulator/);
    await expect(page.getByTestId('link-swagger')).toHaveAttribute('href', /\/swagger/);
    // Local demonstration: the shared password is shown. Internet-facing (MAAKOM_SHOW_DEMO_PASSWORD=false): it is not.
    if (await page.getByTestId('demo-password-hidden').count()) {
      await expect(page.getByTestId('demo-password-hidden')).toBeVisible();
      expect(await page.content()).not.toContain(demoCredential());
    } else {
      await expect(page.getByTestId('demo-password')).not.toBeEmpty();
    }
  });

  test('health endpoints report the platform ready', async ({ request }) => {
    expect((await request.get('/health/live')).status()).toBe(200);
    const ready = await request.get('/health/ready');
    expect(ready.status()).toBe(200);
    expect(JSON.stringify(await ready.json())).toMatch(/Healthy/);
  });

  test('APIs reject anonymous callers with 401 (no sign-in page, no stack trace)', async ({ request }) => {
    const res = await request.get('/api/app/case', { headers: { Accept: 'application/json' } });
    expect(res.status()).toBe(401);
    expect(await res.text()).not.toMatch(/Exception|at Maakom\./);
  });

  test('OpenID Connect discovery advertises the public origin behind the reverse proxy', async ({ request, baseURL }) => {
    const doc = await (await request.get('/.well-known/openid-configuration')).json();
    const origin = new URL(baseURL!).origin;
    expect(doc.issuer).toBe(`${origin}/`);
    expect(doc.authorization_endpoint).toBe(`${origin}/connect/authorize`);
    expect(doc.token_endpoint).toBe(`${origin}/connect/token`);
    expect(doc.code_challenge_methods_supported).toContain('S256');
  });

  test('Swagger UI is served', async ({ page }) => {
    await page.goto('/swagger/index.html');
    await expect(page.locator('#swagger-ui')).toBeVisible();
  });
});
