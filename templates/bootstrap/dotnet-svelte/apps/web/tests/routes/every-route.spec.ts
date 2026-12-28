import { expect, test } from '@playwright/test';

const routes = ['/', '/new'] as const;

for (const route of routes) {
  test(`route ${route} renders without runtime errors`, async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (error) => errors.push(error.message));
    await page.goto(route);
    await expect(page.locator('main')).toBeVisible();
    expect(errors).toEqual([]);
  });
}
