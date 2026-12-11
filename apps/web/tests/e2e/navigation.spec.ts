import { test, expect } from '@playwright/test';

test.describe('Arabic Diraco Platform Routing & Navigation', () => {
  test('navigates to News page and renders SEO tags', async ({ page }) => {
    await page.goto('/news');
    await expect(page).toHaveTitle(/News/);

    // Verify canonical tag exists
    const canonical = page.locator('link[rel="canonical"]');
    await expect(canonical).toHaveCount(1);
  });

  test('navigates to Podcasts page', async ({ page }) => {
    await page.goto('/podcasts');
    await expect(page).toHaveTitle(/Podcasts/);
  });

  test('navigates to Radio page', async ({ page }) => {
    await page.goto('/radio');
    await expect(page).toHaveTitle(/Radio/);
  });

  test('navigates to Books page', async ({ page }) => {
    await page.goto('/books');
    await expect(page).toHaveTitle(/Books/);
  });

  test('navigates to Discover page', async ({ page }) => {
    await page.goto('/discover');
    await expect(page).toHaveTitle(/Discover/);
  });

  test('navigates to Search page and renders search input', async ({ page }) => {
    await page.goto('/search?q=technology');
    await expect(page).toHaveTitle(/Search/);

    const searchInput = page.locator('input[type="search"]');
    await expect(searchInput).toBeVisible();
    await expect(searchInput).toHaveValue('technology');
  });
});
