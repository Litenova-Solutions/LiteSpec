import { describe, expect, it } from 'vitest';
import {
	SEED_EXPENSES,
	categoryTotals,
	fromCents,
	toCents,
	totalsOf,
	trendOf
} from './seed.js';

// Expected values are worked out from the seed rows by hand, not read back
// from the helpers.
describe('toCents', () => {
	it('reads two-place decimal text into cents', () => {
		expect(toCents('84.20')).toBe(8420);
		expect(toCents('0.05')).toBe(5);
		expect(toCents('0.00')).toBe(0);
	});

	it('refuses text that is not an amount with two places', () => {
		expect(() => toCents('1.5')).toThrow();
		expect(() => toCents('-1.00')).toThrow();
		expect(() => toCents('12')).toThrow();
	});
});

describe('fromCents', () => {
	it('writes cents as two-place decimal text', () => {
		expect(fromCents(162859)).toBe('1628.59');
		expect(fromCents(5)).toBe('0.05');
		expect(fromCents(0)).toBe('0.00');
	});
});

describe('totalsOf', () => {
	it('sums the seed set: total, approved, awaiting approval and draft count', () => {
		expect(totalsOf(SEED_EXPENSES)).toEqual({
			total: '1628.59',
			approved: '970.60',
			awaiting: '451.90',
			awaitingCount: 2,
			drafts: 2
		});
	});

	it('sums an empty set to zero', () => {
		expect(totalsOf([])).toEqual({
			total: '0.00',
			approved: '0.00',
			awaiting: '0.00',
			awaitingCount: 0,
			drafts: 0
		});
	});
});

describe('trendOf', () => {
	it('reports up, down and flat against the earlier figure', () => {
		expect(trendOf('1628.59', '1410.00')).toBe('up');
		expect(trendOf('970.60', '1005.00')).toBe('down');
		expect(trendOf('905.00', '905.00')).toBe('flat');
	});
});

describe('categoryTotals', () => {
	it('totals each category, largest first, with its share to one decimal', () => {
		expect(categoryTotals(SEED_EXPENSES)).toEqual([
			{ category: 'Training', amount: '650.00', sharePercent: 39.9 },
			{ category: 'Travel', amount: '479.25', sharePercent: 29.4 },
			{ category: 'Meals', amount: '320.60', sharePercent: 19.7 },
			{ category: 'Office', amount: '119.99', sharePercent: 7.4 },
			{ category: 'Equipment', amount: '58.75', sharePercent: 3.6 }
		]);
	});

	it('returns no categories for an empty set', () => {
		expect(categoryTotals([])).toEqual([]);
	});
});
