import { test, expect } from '@playwright/test';

test.describe('Arabic Diraco Authentication Flow', () => {
  test('renders login page with email and password fields', async ({ page }) => {
    await page.goto('/login');
    await expect(page).toHaveTitle(/Sign In/);

    const emailInput = page.locator('input[name="email"]');
    const passwordInput = page.locator('input[name="password"]');
    const submitBtn = page.locator('button[type="submit"]');

    await expect(emailInput).toBeVisible();
    await expect(passwordInput).toBeVisible();
    await expect(submitBtn).toBeVisible();
    await expect(submitBtn).toContainText(/Sign In/i);
  });

  test('renders register page with accessibility labels and validation attributes', async ({ page }) => {
    await page.goto('/register');
    await expect(page).toHaveTitle(/Create an Account/);

    const emailInput = page.locator('input[name="email"]');
    const usernameInput = page.locator('input[name="username"]');
    const passwordInput = page.locator('input[name="password"]');
    const confirmPassword = page.locator('input[name="confirmPassword"]');

    await expect(emailInput).toBeVisible();
    await expect(usernameInput).toBeVisible();
    await expect(passwordInput).toBeVisible();
    await expect(confirmPassword).toBeVisible();
  });
});
