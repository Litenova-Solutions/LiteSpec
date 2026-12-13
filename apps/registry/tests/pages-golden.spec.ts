import playwrightPkg from '@playwright/test';
import type { expect as expectType, test as testType } from '@playwright/test';
import { GALLERY_ENTRIES } from '../src/lib/pages/gallery.ts';

// One golden per gallery page, state and width, light theme, default density.
// The clock is fixed and motion reduced so a golden changes only when the page
// does. The controls strip is hidden with controls=0; nothing is masked because
// the gallery draws no dynamic region.
// The named exports do not bind under this runtime, so the test API comes from the
// default export, as tests/component-stress.spec.ts does.
const { test, expect } = playwrightPkg as unknown as { test: typeof testType; expect: typeof expectType };

const WIDTHS = [390, 1280] as const;
const FIXED_TIME = new Date('2026-12-12T09:00:00Z');

test.use({ reducedMotion: 'reduce', colorScheme: 'light' });

for (const entry of GALLERY_ENTRIES) {
	for (const state of entry.states) {
		for (const width of WIDTHS) {
			test(`${entry.slug} is ${state} at ${width} px`, async ({ page }) => {
				await page.clock.setFixedTime(FIXED_TIME);
				await page.setViewportSize({ width, height: 900 });
				await page.goto(`/pages/${entry.slug}/?state=${state}&theme=light&controls=0`);
				await expect(page.locator('div[data-state]:not([data-slot])').first()).toHaveAttribute('data-state', state);
				await expect(page.locator('html')).not.toHaveClass(/(^|\s)dark(\s|$)/);
				// The controls strip is server-rendered and removed on hydration; wait for that before the image.
				await expect(page.getByRole('navigation', { name: 'Gallery controls' })).toHaveCount(0);
				await page.evaluate(() => document.fonts.ready);
				await expect(page).toHaveScreenshot(`${entry.slug}-${state}-${width}.png`, { fullPage: true });
			});
		}
	}
}
