import playwrightPkg from '@playwright/test';
import type { expect as expectType, test as testType, Page } from '@playwright/test';
import { GALLERY_ENTRIES } from '../src/lib/pages/gallery.ts';

// Page-level contracts of every Pages gallery page, drawn in the real shell at a
// phone and a desktop width in both themes. The expected values come from the
// verification plan (8.3, T3), the WAI-ARIA Authoring Practices and the landmark
// roles, not from the code under test. The item-level contracts live in
// component-stress.spec.ts.
// The named exports do not bind under this runtime, so the test API comes from the
// default export, as tests/pages-golden.spec.ts does.
const { test, expect } = playwrightPkg as unknown as { test: typeof testType; expect: typeof expectType };

const WIDTHS = [390, 1280] as const;
const THEMES = ['light', 'dark'] as const;
const FIXED_TIME = new Date('2026-12-12T09:00:00Z');

// The shell's skip link label and the id of the one main landmark it targets.
const SKIP_LINK_NAME = 'Skip to main content';
const MAIN_ID = 'main-content';
// Tab presses allowed before focus must return to the start of the document.
const MAX_TAB_STOPS = 80;
// Slugs of pages drawn without the shell. Such a page has no navigation before its
// content, so it has no skip link requirement; it still needs one main and one h1.
// Every gallery page is drawn inside the shell, so the list is empty.
const PAGES_WITHOUT_SHELL: readonly string[] = [];

// One Tab stop as the page reports it after the press.
interface FocusStop {
	label: string;
	region: 'header' | 'other' | 'none';
	visible: boolean;
	hitOk: boolean;
	follows: boolean;
	sameAsPrevious: boolean;
	wrapped: boolean;
}

// Runs in the page after each Tab press. It records the focused element and reports
// what the contracts need. It is serialized by Playwright, so it takes no outside values.
function probeFocus(): FocusStop {
	const describe = (el: Element): string => {
		const text = (el.getAttribute('aria-label') ?? el.textContent ?? '').trim().replace(/\s+/g, ' ').slice(0, 40);
		return `${el.tagName.toLowerCase()}${el.id ? `#${el.id}` : ''}${text ? ` "${text}"` : ''}`;
	};
	const win = window as unknown as { __focusLog?: Element[] };
	const log = (win.__focusLog ??= []);
	const el = document.activeElement;
	const prev = log.at(-1);
	const base: FocusStop = { label: '', region: 'none', visible: false, hitOk: false, follows: false, sameAsPrevious: false, wrapped: false };
	if (el === null || el === document.body || el === document.documentElement) {
		return { ...base, label: 'document', wrapped: true };
	}
	if (el === prev) {
		return { ...base, label: describe(el), sameAsPrevious: true };
	}
	if (el === log[0]) {
		return { ...base, label: describe(el), wrapped: true };
	}
	log.push(el);
	const rect = el.getBoundingClientRect();
	// A link that wraps has one box per line, and the middle of the whole box can be empty space.
	// The hit test uses the first line box, which holds drawn text.
	const lineBox = el.getClientRects()[0] ?? rect;
	const cx = lineBox.left + lineBox.width / 2;
	const cy = lineBox.top + lineBox.height / 2;
	const inViewport = cx >= 0 && cy >= 0 && cx < window.innerWidth && cy < window.innerHeight;
	const hit = inViewport ? document.elementFromPoint(cx, cy) : null;
	const inHeader = el.closest('[data-region="header"]') !== null;
	const inOther = !inHeader && el.closest('[data-region]') !== null;
	return {
		label: describe(el),
		region: inHeader ? 'header' : inOther ? 'other' : 'none',
		visible: rect.width > 0 && rect.height > 0 && (el.checkVisibility ? el.checkVisibility({ visibilityProperty: true }) : true),
		hitOk: hit !== null && (hit === el || el.contains(hit)),
		follows: prev === undefined || (prev.compareDocumentPosition(el) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0,
		sameAsPrevious: false,
		wrapped: false
	};
}

async function openPage(page: Page, slug: string, state: string, theme: string): Promise<void> {
	await page.goto(`/pages/${slug}/?state=${state}&theme=${theme}&controls=0`);
	// The page root comes first in the document; a block inside it may carry its own data-state.
	await expect(page.locator('div[data-state]:not([data-slot])').first()).toHaveAttribute('data-state', state);
	if (theme === 'dark') {
		await expect(page.locator('html')).toHaveClass(/(^|\s)dark(\s|$)/);
	} else {
		await expect(page.locator('html')).not.toHaveClass(/(^|\s)dark(\s|$)/);
	}
	await expect(page.getByRole('navigation', { name: 'Gallery controls' })).toHaveCount(0);
	await page.evaluate(() => document.fonts.ready);
}

// Presses Tab until focus returns to the document, at most MAX_TAB_STOPS times.
async function tabStops(page: Page): Promise<{ stops: FocusStop[]; wrapped: boolean }> {
	const stops: FocusStop[] = [];
	for (let press = 0; press < MAX_TAB_STOPS; press++) {
		await page.keyboard.press('Tab');
		const stop = await page.evaluate(probeFocus);
		if (stop.wrapped) return { stops, wrapped: true };
		stops.push(stop);
		if (stop.sameAsPrevious) break;
	}
	return { stops, wrapped: false };
}

for (const entry of GALLERY_ENTRIES) {
	const exemptFromSkipLink = PAGES_WITHOUT_SHELL.includes(entry.slug);

	for (const state of entry.states) {
		for (const width of WIDTHS) {
			for (const theme of THEMES) {
				test(`${entry.slug} is ${state} at ${width} px in ${theme}`, async ({ page }) => {
					await page.clock.setFixedTime(FIXED_TIME);
					await page.setViewportSize({ width, height: 900 });

					// One h1, one main, landmarks, language and title.
					await openPage(page, entry.slug, state, theme);
					const visibleH1 = page.locator('h1').filter({ visible: true });
					await expect.soft(visibleH1, 'exactly one visible h1').toHaveCount(1);
					await expect.soft(page.locator('main h1').filter({ visible: true }), 'the visible h1 is inside main').toHaveCount(1);
					const h1Texts = await visibleH1.allInnerTexts();
					expect.soft(
						h1Texts.every((text) => text.trim() !== ''),
						`the h1 has text (observed ${JSON.stringify(h1Texts)})`
					).toBe(true);

					await expect.soft(page.getByRole('main'), 'exactly one main landmark').toHaveCount(1);
					const nestedMain = await page.evaluate(() => {
						const main = document.querySelector('main, [role=main]');
						const outer = main?.parentElement?.closest(
							'header, nav, aside, footer, [role=banner], [role=navigation], [role=complementary], [role=contentinfo], [role=region], [role=form], [role=search]'
						);
						return outer ? outer.tagName.toLowerCase() : null;
					});
					expect.soft(nestedMain, 'main is not nested inside another landmark').toBeNull();

					for (const role of ['banner', 'contentinfo'] as const) {
						const count = await page.getByRole(role).count();
						expect.soft(count, `at most one ${role} landmark`).toBeLessThanOrEqual(1);
					}
					for (const role of ['navigation', 'region', 'complementary'] as const) {
						const instances = await page.getByRole(role).all();
						if (instances.length > 1) {
							for (const instance of instances) {
							await expect.soft(instance, `every ${role} landmark has an accessible name`).toHaveAccessibleName(/\S/);
							}
						}
					}

					const meta = await page.evaluate(() => ({ lang: document.documentElement.lang, title: document.title }));
					expect.soft(meta.lang, 'html lang is set').toMatch(/\S/);
					expect.soft(meta.title, 'document title is not empty').toMatch(/\S/);
					// The page template sets the document title, so the gallery route's own title never stays.
					expect.soft(meta.title, 'the page template sets the document title').not.toContain('Pages gallery');

					// Skip link: the first Tab reaches it, Enter moves focus into main.
					if (exemptFromSkipLink) {
						const navigationBeforeMain = await page.evaluate(() => {
							const main = document.querySelector('main, [role=main]');
							const lead = document.querySelector('nav, [role=navigation], header');
							return main !== null && lead !== null && (lead.compareDocumentPosition(main) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0;
						});
						expect.soft(navigationBeforeMain, 'an exempt page has no navigation before its content').toBe(false);
					} else {
						const skipLink = page.getByRole('link', { name: SKIP_LINK_NAME });
						// A page that opens with an error summary moves focus to it, so the reader hears the refusal
						// first. That is the one allowed start; the skip link stays reachable backwards from it.
						const summaryTakesFocus = await page.evaluate(() => {
							const active = document.activeElement;
							const main = document.querySelector('main, [role=main]');
							return active !== null && main !== null && main.contains(active) && active.getAttribute('data-slot') === 'error-summary';
						});
						if (summaryTakesFocus) {
							let reached = false;
							for (let press = 0; press < MAX_TAB_STOPS && !reached; press += 1) {
								await page.keyboard.press('Shift+Tab');
								reached = await skipLink.evaluate((element) => element === document.activeElement);
							}
							expect.soft(reached, 'Shift+Tab from the error summary reaches the skip link').toBe(true);
						} else {
							await page.keyboard.press('Tab');
							await expect.soft(skipLink, 'the first Tab focuses the skip link').toBeFocused();
						}
						await expect.soft(skipLink, 'the skip link is visible while focused').toBeVisible();
						const box = await skipLink.boundingBox();
						expect.soft(
							box !== null && box.width > 0 && box.height > 0 && box.x >= 0 && box.y >= 0 && box.x + box.width <= width,
							`the skip link is on screen (observed ${JSON.stringify(box)})`
						).toBe(true);
						const skipTargetIsMain = await page.evaluate(
							(id) => document.querySelector('main, [role=main]')?.id === id,
							MAIN_ID
						);
						expect.soft(skipTargetIsMain, 'the skip link target is the one main landmark').toBe(true);

						await page.keyboard.press('Enter');
						const focusInMain = await page.evaluate(() => {
							const main = document.querySelector('main, [role=main]');
							const active = document.activeElement;
							return main !== null && active !== null && main.contains(active);
						});
						expect.soft(focusInMain, 'Enter on the skip link moves focus into main').toBe(true);

						await page.keyboard.press('Tab');
						const nextInMain = await page.evaluate(() => {
							const main = document.querySelector('main, [role=main]');
							const active = document.activeElement;
							return main !== null && active !== null && active !== main && main.contains(active);
						});
						expect.soft(nextInMain, 'the next Tab after the skip link lands on a focusable element inside main').toBe(true);
					}

					// Focus order, from a fresh load.
					await openPage(page, entry.slug, state, theme);
					const positiveTabindex = await page.evaluate(() =>
						Array.from(document.querySelectorAll('[tabindex]'))
							.filter((el) => Number(el.getAttribute('tabindex')) > 0)
							.map((el) => el.tagName.toLowerCase())
					);
					expect.soft(positiveTabindex, 'no element has a tabindex above 0').toEqual([]);

					const { stops, wrapped } = await tabStops(page);
					expect.soft(wrapped, `focus returns to the document start within ${MAX_TAB_STOPS} Tab presses`).toBe(true);
					expect.soft(
						stops.filter((stop) => !stop.follows).map((stop) => stop.label),
						'each tab stop follows the previous one in document order'
					).toEqual([]);
					expect.soft(
						stops.filter((stop) => !stop.visible).map((stop) => stop.label),
						'each tab stop is visible'
					).toEqual([]);
					expect.soft(
						stops.filter((stop) => !stop.hitOk).map((stop) => stop.label),
						'each tab stop is on screen and not covered by another element at its center'
					).toEqual([]);
					expect.soft(
						stops.filter((stop) => stop.sameAsPrevious).map((stop) => stop.label),
						'focus does not stay on one element after a Tab press'
					).toEqual([]);

					// On a template page the command zone (the header region) comes before the other regions.
					const headerStops = stops.flatMap((stop, index) => (stop.region === 'header' ? [index] : []));
					const otherStops = stops.flatMap((stop, index) => (stop.region === 'other' ? [index] : []));
					if (headerStops.length > 0 && otherStops.length > 0) {
						expect.soft(
							Math.max(...headerStops) < Math.min(...otherStops),
							'the commands in the header region are reached before the other regions'
						).toBe(true);
					}
				});
			}
		}
	}
}
