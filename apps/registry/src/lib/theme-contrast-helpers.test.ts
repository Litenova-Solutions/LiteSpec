import { describe, expect, it } from 'vitest';
import {
	checkThemePairs,
	contrastRatio,
	parseColor,
	suggestAdjustedForeground,
	WCAG_THRESHOLDS
} from '#blocks/theme-contrast-helpers.js';

// Expected ratios come from the WCAG 2.2 contrast formula, (L1 + 0.05) / (L2 + 0.05), with relative luminance
// L = 0.2126 R + 0.7152 G + 0.0722 B on linearized sRGB channels.

describe('parseColor', () => {
	it('reads the three hex forms with their channels and alpha', () => {
		expect(parseColor('#ffffff')).toEqual({ r: 255, g: 255, b: 255, a: 1 });
		expect(parseColor('#102030')).toEqual({ r: 16, g: 32, b: 48, a: 1 });
		expect(parseColor('#ffffff80')).toEqual({ r: 255, g: 255, b: 255, a: 128 / 255 });
	});

	it('expands the three digit form to the six digit form', () => {
		expect(parseColor('#fff')).toEqual(parseColor('#ffffff'));
		expect(parseColor('#1a2')).toEqual(parseColor('#11aa22'));
	});

	it('refuses text that is not a hex color, with no color and no throw', () => {
		expect(parseColor('blue')).toBeNull();
		expect(parseColor('ffffff')).toBeNull();
		expect(parseColor('#ggg')).toBeNull();
		expect(parseColor('#12345')).toBeNull();
		expect(parseColor('#fffffff')).toBeNull();
		expect(parseColor('')).toBeNull();
	});
});

describe('contrastRatio', () => {
	it('is exactly 21 for black on white, in either order', () => {
		expect(contrastRatio('#000000', '#ffffff')).toBe(21);
		expect(contrastRatio('#ffffff', '#000000')).toBe(21);
	});

	it('is 1 for white on white', () => {
		expect(contrastRatio('#ffffff', '#ffffff')).toBe(1);
	});

	it('is 4.54 for the threshold gray #767676 on white, which passes 4.5', () => {
		expect(contrastRatio('#767676', '#ffffff')).toBe(4.54);
	});

	it('is 4.47 for #777777 on white, rounded down from 4.478, which fails 4.5', () => {
		expect(contrastRatio('#777777', '#ffffff')).toBe(4.47);
	});

	it('reads the shorthand white as the same color as #ffffff', () => {
		expect(contrastRatio('#000', '#fff')).toBe(contrastRatio('#000000', '#ffffff'));
	});

	it('composites a fully transparent foreground to the background, so the ratio is 1', () => {
		expect(contrastRatio('#00000000', '#ffffff')).toBe(1);
		expect(contrastRatio('#ff000000', '#ffffff')).toBe(1);
	});

	it('gives 0 for a color that does not parse, and never throws', () => {
		expect(contrastRatio('nope', '#ffffff')).toBe(0);
		expect(contrastRatio('#000000', 'nope')).toBe(0);
	});
});

describe('checkThemePairs', () => {
	it('compares the unrounded ratio: 4.478 fails a minimum of 4.48 although it rounds to 4.48', () => {
		const result = checkThemePairs([{ id: 'near', foreground: '#777777', background: '#ffffff', role: 'text' }], { ...WCAG_THRESHOLDS, text: 4.48 });
		expect(result.pairs[0]?.passes).toBe(false);
		expect(result.pairs[0]?.ratio).toBe(4.47);
	});

	it('marks a pair passing at exactly its minimum and failing just below it', () => {
		const result = checkThemePairs(
			[
				{ id: 'at-minimum', foreground: '#767676', background: '#ffffff', role: 'text' },
				{ id: 'below-minimum', foreground: '#777777', background: '#ffffff', role: 'text' }
			],
			{ ...WCAG_THRESHOLDS, text: 4.54 }
		);
		expect(result.pairs).toEqual([
			{ id: 'at-minimum', ratio: 4.54, required: 4.54, passes: true },
			{ id: 'below-minimum', ratio: 4.47, required: 4.54, passes: false }
		]);
		expect(result.passes).toBe(false);
	});

	it('takes the minimum of each role from the thresholds: 4.5 for text and 3 for large text and components', () => {
		const result = checkThemePairs(
			[
				{ id: 'text', foreground: '#777777', background: '#ffffff', role: 'text' },
				{ id: 'large', foreground: '#777777', background: '#ffffff', role: 'large-text' },
				{ id: 'component', foreground: '#777777', background: '#ffffff', role: 'component' }
			],
			WCAG_THRESHOLDS
		);
		expect(result.pairs.map((pair) => [pair.id, pair.required, pair.passes])).toEqual([
			['text', 4.5, false],
			['large', 3, true],
			['component', 3, true]
		]);
	});

	it('gives ratio 0 and a failing pair for a color that does not parse', () => {
		const result = checkThemePairs([{ id: 'garbage', foreground: 'red-ish', background: '#ffffff', role: 'text' }], WCAG_THRESHOLDS);
		expect(result.pairs).toEqual([{ id: 'garbage', ratio: 0, required: 4.5, passes: false }]);
		expect(result.passes).toBe(false);
	});

	it('passes overall only when every pair passes, and never for an empty list', () => {
		expect(checkThemePairs([], WCAG_THRESHOLDS).passes).toBe(false);
		expect(
			checkThemePairs([{ id: 'ink', foreground: '#000000', background: '#ffffff', role: 'text' }], WCAG_THRESHOLDS).passes
		).toBe(true);
	});

	it('refuses a minimum that is zero or not a number, with a RangeError', () => {
		expect(() => checkThemePairs([], { ...WCAG_THRESHOLDS, text: 0 })).toThrow(RangeError);
		expect(() => checkThemePairs([], { ...WCAG_THRESHOLDS, component: Number.NaN })).toThrow(RangeError);
	});
});

describe('suggestAdjustedForeground', () => {
	it('returns a foreground that passes the required ratio when it can be reached', () => {
		const suggestion = suggestAdjustedForeground('#777777', '#ffffff', 4.5);
		expect(suggestion).not.toBeNull();
		expect(contrastRatio(suggestion ?? '', '#ffffff')).toBeGreaterThanOrEqual(4.5);
	});

	it('returns the foreground as it is when it already passes', () => {
		expect(suggestAdjustedForeground('#000000', '#ffffff', 4.5)).toBe('#000000');
	});

	it('returns null when neither black nor white reaches the ratio: #7f7f7f on #808080 at 7', () => {
		// Black on #808080 is about 5.3 and white is about 3.9, so neither reaches 7.
		expect(suggestAdjustedForeground('#7f7f7f', '#808080', 7)).toBeNull();
	});

	it('returns null for a color that does not parse', () => {
		expect(suggestAdjustedForeground('nope', '#ffffff', 4.5)).toBeNull();
		expect(suggestAdjustedForeground('#777777', 'nope', 4.5)).toBeNull();
	});
});
