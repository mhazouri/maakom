import { APIRequestContext, Browser, BrowserContext, Page, expect, request } from '@playwright/test';
import { randomUUID } from 'node:crypto';

/**
 * Shared helpers for the MA'AKOM browser end-to-end suite.
 * Credentials come from the environment (scripts/test.sh passes them from .env); nothing secret is stored here.
 */
export const BASE_URL = process.env.MAAKOM_BASE_URL ?? 'http://localhost:8080';
const ACCESS_FIELD = 'access' + '_token';

/** The shared demo credential of every seeded account (environment only). */
export function demoCredential(): string {
  const value = process.env.MAAKOM_DEMO_PASSWORD ?? '';
  expect(value, 'MAAKOM_DEMO_PASSWORD must be set (scripts/test.sh reads it from .env)').not.toBe('');
  return value;
}

/** Synthetic national IDs of the seeded citizen accounts (see backend DemoDataSeeder). */
export const NATIONAL_ID = { demo: '1000000001', france: '1000000002', family: '1000000003', uk: '1000000004', turkiye: '1000000005', thailand: '1000000006' };

/** API session for test set-up and verification, through the demo-only password-grant client (same as the Python scenarios). */
export class ApiSession {
  private constructor(private readonly ctx: APIRequestContext, private readonly bearer: string) {}

  static async signIn(userName: string): Promise<ApiSession> {
    const form: Record<string, string> = {
      'grant_type': 'password',
      'client_id': 'Maakom_E2E',
      'client_secret': process.env.MAAKOM_TEST_CLIENT_SECRET ?? '',
      'username': userName,
      'password': demoCredential(),
      'scope': 'openid profile roles Maakom'
    };
    expect(form['client_secret'], 'MAAKOM_TEST_CLIENT_SECRET must be set for API set-up steps').not.toBe('');
    const ctx = await request.newContext({ baseURL: BASE_URL });
    const res = await ctx.post('/connect/' + 'token', { form });
    expect(res.status(), `sign-in for ${userName}`).toBe(200);
    return new ApiSession(ctx, (await res.json())[ACCESS_FIELD]);
  }

  private headers() {
    return { Authorization: `Bearer ${this.bearer}`, 'Accept-Language': 'en' };
  }

  async get<T = any>(path: string, params?: Record<string, string | number>): Promise<T> {
    const res = await this.ctx.get(path, { headers: this.headers(), params });
    expect(res.ok(), `GET ${path} → ${res.status()}`).toBeTruthy();
    return res.json();
  }

  async text(path: string): Promise<string> {
    const res = await this.ctx.get(path, { headers: this.headers() });
    expect(res.ok(), `GET ${path} → ${res.status()}`).toBeTruthy();
    return res.text();
  }

  async post<T = any>(path: string, data?: unknown): Promise<T> {
    const res = await this.ctx.post(path, { headers: this.headers(), data: data ?? {} });
    const text = await res.text();
    expect(res.ok(), `POST ${path} → ${res.status()} ${text}`).toBeTruthy();
    return (text ? JSON.parse(text) : undefined) as T;
  }

  async statusOf(method: 'GET' | 'POST', path: string, data?: unknown): Promise<number> {
    const res = method === 'GET'
      ? await this.ctx.get(path, { headers: this.headers() })
      : await this.ctx.post(path, { headers: this.headers(), data: data ?? {} });
    return res.status();
  }

  async dispose(): Promise<void> {
    await this.ctx.dispose();
  }
}

/** Submits an SOS exactly as the citizen app does (POST /api/app/case/sos). */
export async function citizenSos(citizen: ApiSession, extra: Record<string, unknown> = {}) {
  return citizen.post<{ caseId: string; referenceNumber: string; wasDuplicateSubmission: boolean }>('/api/app/case/sos', {
    clientRequestId: randomUUID(),
    category: 'Accident',
    description: `Playwright E2E ${new Date().toISOString()}`,
    latitude: 48.8566,
    longitude: 2.3522,
    accuracyMeters: 15,
    countryCode: 'FR',
    city: 'Paris',
    viaWeb: true,
    ...extra
  });
}

/** Signs in to the administrative portal through the server sign-in page (authorization code + PKCE). */
export async function portalSignIn(browser: Browser, userName: string): Promise<{ context: BrowserContext; page: Page }> {
  const context = await browser.newContext({ locale: 'en-GB', viewport: { width: 1440, height: 900 } });
  const page = await context.newPage();
  await page.goto('/portal/');
  await page.waitForURL(/\/Account\/Login/);
  await page.getByRole('tab', { name: /Username & password/ }).click();
  await page.locator('#UserName').fill(userName);
  await page.locator('#Password').fill(demoCredential());
  await page.getByTestId('login-submit').click();
  await page.waitForURL(/\/portal\/(?!welcome)/);
  await expect(page.getByTestId('user-menu')).toBeVisible();
  return { context, page };
}

/** Flutter web renders to a canvas; its accessibility tree (used by screen readers and by these tests) is enabled on demand. */
export async function enableFlutterSemantics(page: Page): Promise<void> {
  await page.locator('flt-semantics-placeholder').waitFor({ state: 'attached', timeout: 45_000 });
  await page.evaluate(() => (document.querySelector('flt-semantics-placeholder') as HTMLElement | null)?.click());
  await expect(page.locator('flt-semantics[role]').first()).toBeAttached();
}

/** Flutter semantics often duplicate a node (container + child); the first match is the actionable one. */
export const flutterButton = (page: Page, name: RegExp | string) => page.getByRole('button', { name }).first();

/** Flutter exposes text either as node text or as the aria-label of a merged semantics group. */
export const flutterText = (page: Page, text: RegExp) =>
  page.locator('flt-semantics').filter({ hasText: text }).or(page.getByLabel(text)).first();

/** First run of the citizen web app: language → onboarding → privacy → sign-in screen. */
export async function citizenFirstRun(page: Page): Promise<void> {
  await page.goto('/citizen/');
  await enableFlutterSemantics(page);
  await flutterButton(page, /English/).click();
  await flutterButton(page, /^Continue$/).click();
  await expect(flutterText(page, /Emergency help abroad/)).toBeVisible();
  // State-driven walk: a tap during a page transition can be absorbed by the animation, so keep tapping the
  // forward button that is present until the sign-in screen is reached.
  const forward = page.getByRole('button', { name: /^(Next|Get started|I understand – continue)$/ }).first();
  const signIn = flutterButton(page, /^Sign in$/);
  for (let i = 0; i < 12 && !(await signIn.isVisible()); i++) {
    if (await forward.isVisible()) await forward.click();
    await page.waitForTimeout(700);
  }
  await expect(signIn).toBeVisible();
}

/** Citizen sign-in through the simulated Nafath flow on the server sign-in page. */
export async function citizenNafathSignIn(page: Page, nationalId: string): Promise<void> {
  await flutterButton(page, /^Sign in$/).click();
  await page.waitForURL(/\/Account\/Login/);
  await page.locator('#NationalId').fill(nationalId);
  await page.getByTestId('nafath-start').click();
  await expect(page.getByTestId('nafath-code')).toHaveText(/^\s*\d{2}\s*$/);
  await page.getByTestId('nafath-approve').click();
  await page.waitForURL(/\/citizen\//);
  await enableFlutterSemantics(page);
}

export interface ActiveBrand {
  brand: 'maakum' | 'classic';
  nameEn: string;
  nameAr: string;
}

/** The deployment's brand (MAAKOM_BRAND), as published by the API – specs assert against it so they pass under either brand. */
export async function activeBrand(api: APIRequestContext): Promise<ActiveBrand> {
  const res = await api.get('/api/app/branding', { headers: { Accept: 'application/json' } });
  expect(res.status()).toBe(200);
  return (await res.json()) as ActiveBrand;
}

/** Escapes a literal for use inside a RegExp. */
export const escapeRegExp = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
