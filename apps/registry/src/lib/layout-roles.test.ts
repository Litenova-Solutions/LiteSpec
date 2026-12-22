import { describe, expect, it } from 'vitest';
import {
	gapClass,
	gridMinClass,
	headingLevelForDepth,
	justifyClass,
	measureClass,
	splitColumnsClass,
	type AsideSide,
	type AsideWidth,
	type GapRole,
	type GridMin,
	type JustifyRole,
	type MeasureRole
} from '#blocks/layout-roles.js';

// Expected values come from the layout specification: the spacing roles are
// the four L0 gap tokens, a Section heading starts at h2 and steps one level
// per nested Section up to h6, and every class is a fixed Tailwind class so
// the build generates it.

const staticClass = /^[a-z@\[\]_(),:\-0-9.%]+$/;

describe('headingLevelForDepth', () => {
	it('positive: depth 1 is an h2 and depth 2 is an h3', () => {
		expect(headingLevelForDepth(1)).toBe(2);
		expect(headingLevelForDepth(2)).toBe(3);
	});

	it('positive: depth 5 is an h6', () => {
		expect(headingLevelForDepth(5)).toBe(6);
	});

	it('boundary: depth 6 and depth 9 stay at h6', () => {
		expect(headingLevelForDepth(6)).toBe(6);
		expect(headingLevelForDepth(9)).toBe(6);
	});

	it('negative: depth 0 and below fall back to h2', () => {
		expect(headingLevelForDepth(0)).toBe(2);
		expect(headingLevelForDepth(-3)).toBe(2);
	});
});

describe('gapClass', () => {
	const expected: Record<GapRole, string> = {
		tight: 'gap-tight',
		group: 'gap-group',
		section: 'gap-section',
		page: 'gap-page'
	};

	it('positive: each spacing role maps to its token utility', () => {
		for (const role of Object.keys(expected) as GapRole[]) {
			expect(gapClass[role]).toBe(expected[role]);
		}
	});

	it('negative: no role maps to an empty or raw value', () => {
		for (const role of Object.keys(gapClass) as GapRole[]) {
			expect(gapClass[role]).toMatch(staticClass);
			expect(gapClass[role]).not.toBe('');
		}
	});
});

describe('justifyClass', () => {
	const expected: Record<JustifyRole, string> = {
		start: 'justify-start',
		center: 'justify-center',
		end: 'justify-end',
		between: 'justify-between'
	};

	it('positive: each justify role maps to its flex class', () => {
		for (const role of Object.keys(expected) as JustifyRole[]) {
			expect(justifyClass[role]).toBe(expected[role]);
		}
	});

	it('boundary: every justify class is a static class string', () => {
		for (const role of Object.keys(justifyClass) as JustifyRole[]) {
			expect(justifyClass[role]).toMatch(staticClass);
		}
	});
});

describe('gridMinClass', () => {
	const sizes: GridMin[] = ['xs', 'sm', 'md', 'lg'];

	it('positive: every minimum width is an auto-fit track with a min(100%) guard', () => {
		for (const size of sizes) {
			expect(gridMinClass[size]).toMatch(/^grid-cols-\[repeat\(auto-fit,minmax\(min\(100%,\d+rem\),1fr\)\)\]$/);
		}
	});

	it('negative: a larger minimum width is never narrower than a smaller one', () => {
		const widths = sizes.map((size) => Number(/(\d+)rem/.exec(gridMinClass[size])?.[1]));
		expect(widths).toEqual([...widths].sort((a, b) => a - b));
		expect(new Set(widths).size).toBe(sizes.length);
	});
});

describe('splitColumnsClass', () => {
	const sides: AsideSide[] = ['start', 'end'];
	const widths: AsideWidth[] = ['sm', 'md', 'lg'];

	it('positive: the aside at the end takes the column after the main column', () => {
		expect(splitColumnsClass('end', 'sm')).toMatch(/^@lg:grid-cols-\[minmax\(0,1fr\)_\d+rem\]$/);
	});

	it('positive: the aside at the start takes the column before the main column', () => {
		expect(splitColumnsClass('start', 'lg')).toMatch(/^@lg:grid-cols-\[\d+rem_minmax\(0,1fr\)\]$/);
	});

	it('positive: a wider aside width gives a wider aside column', () => {
		const rem = (value: string) => Number(/(\d+)rem/.exec(value)?.[1]);
		expect(rem(splitColumnsClass('end', 'lg'))).toBeGreaterThan(rem(splitColumnsClass('end', 'sm')));
	});

	it('boundary: every side and width pair is a container query class, never a viewport query', () => {
		for (const side of sides) {
			for (const width of widths) {
				expect(splitColumnsClass(side, width)).toMatch(/^@lg:grid-cols-\[/);
			}
		}
	});

	it('negative: no combination falls back to an empty class', () => {
		for (const side of sides) {
			for (const width of widths) {
				expect(splitColumnsClass(side, width)).not.toBe('');
			}
		}
	});
});

describe('measureClass', () => {
	it('positive: prose and form map to their measure classes', () => {
		expect(measureClass.prose).toBe('max-w-prose');
		expect(measureClass.form).toBe('max-w-form-body');
	});

	it('negative: no measure maps to a fixed pixel width', () => {
		for (const role of Object.keys(measureClass) as MeasureRole[]) {
			expect(measureClass[role]).not.toMatch(/px|\[/);
		}
	});
});
