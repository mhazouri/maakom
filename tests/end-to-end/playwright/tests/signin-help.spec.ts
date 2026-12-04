import { expect, test } from '@playwright/test';
import { demoCredential } from './helpers';

/** Demonstration mode: the sign-in page itself explains how to sign in (accounts, shared password, simulated Nafath). */
test.describe('Sign-in page – demonstration help', () => {
  test('shows the shared demo password (or, internet-facing, asks for it); picking a staff account fills the form and signs in', async ({ page }) => {
    await page.goto('/portal/');
    await page.waitForURL(/\/Account\/Login/);
    await expect(page.getByTestId('demo-help')).toBeVisible();

    if (await page.getByTestId('login-demo-password-hidden').count()) {
      // MAAKOM_SHOW_DEMO_PASSWORD=false: the page never contains the password; picking an account fills the username only.
      expect(await page.content()).not.toContain(demoCredential());
      await page.getByTestId('demo-staff-ops.officer').click();
      await expect(page.locator('#UserName')).toHaveValue('ops.officer');
      await expect(page.locator('#Password')).toBeFocused();
      await page.locator('#Password').fill(demoCredential());
    } else {
      await expect(page.getByTestId('login-demo-password')).toHaveText(demoCredential());
      await page.getByTestId('demo-staff-ops.officer').click();
      await expect(page.locator('#UserName')).toHaveValue('ops.officer');
      await expect(page.locator('#Password')).toHaveValue(demoCredential());
    }
    await page.getByTestId('login-submit').click();
    await page.waitForURL(/\/portal\/operations/);
  });

  test('simulated Nafath: picking a demo citizen fills the national ID and the number step explains the simulated approval', async ({ page }) => {
    await page.goto('/portal/');
    await page.waitForURL(/\/Account\/Login/);
    await page.getByRole('tab', { name: /National ID/ }).click();
    // On the portal sign-in the citizen list is collapsed (staff accounts are shown first).
    await expect(page.getByTestId('demo-citizen-citizen.france')).toBeHidden();
    await page.getByText(/Citizens – National ID/).click();
    await page.getByTestId('demo-citizen-citizen.france').click();
    await expect(page.locator('#NationalId')).toHaveValue('1000000002');

    await page.getByTestId('nafath-start').click();
    await expect(page.getByTestId('nafath-code')).toHaveText(/\d{2}/);
    await expect(page.getByText(/In this demonstration there is no app/)).toBeVisible();
    await expect(page.getByTestId('nafath-approve')).toBeVisible();
    // The "I approved – continue" step of the real flow is not offered in the demonstration (it only confused users).
    await expect(page.getByRole('button', { name: /I approved/ })).toHaveCount(0);
  });
});
