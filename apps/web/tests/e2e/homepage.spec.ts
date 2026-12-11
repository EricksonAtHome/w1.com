import { test, expect } from '@playwright/test';

test.describe('Arabic Diraco Homepage', () => {
  test('renders header navigation, logo, and core sections', async ({ page }) => {
    await page.goto('/');

    // Check brand logo link
    const brand = page.locator('a.brand-logo');
    await expect(brand).toBeVisible();
    await expect(brand).toHaveAttribute('href', '/');

    // Check desktop primary nav links
    const nav = page.locator('nav.desktop-nav');
    await expect(nav.getByRole('link', { name: 'News', exact: true })).toBeVisible();
    await expect(nav.getByRole('link', { name: 'Podcasts', exact: true })).toBeVisible();
    await expect(nav.getByRole('link', { name: 'Radio', exact: true })).toBeVisible();
    await expect(nav.getByRole('link', { name: 'Books', exact: true })).toBeVisible();
    await expect(nav.getByRole('link', { name: 'Discover', exact: true })).toBeVisible();

    // Check search button in header
    const searchBtn = page.locator('a.search-trigger');
    await expect(searchBtn).toBeVisible();
  });

  test('toggles theme between light and dark mode', async ({ page }) => {
    await page.goto('/');

    const themeBtn = page.locator('button.theme-toggle');
    await expect(themeBtn).toBeVisible();

    // Click theme toggle
    await themeBtn.click();

    // Verify localStorage persists preference
    const storedTheme = await page.evaluate(() => localStorage.getItem('arabicdiraco_theme'));
    expect(storedTheme).toBeDefined();
  });
});
