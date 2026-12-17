import { describe, expect, it } from 'vitest';
import {
	comparisonOf,
	isCalendarDay,
	isSamePeriod,
	periodCoveredBy,
	periodOf,
	shiftPeriod,
	type Period
} from '#blocks/period-helpers.js';

const may2026: Period = { from: '2026-05-01', to: '2026-05-31' };

describe('periodOf', () => {
	it('names the calendar month, quarter and year that hold the anchor', () => {
		expect(periodOf('month', '2026-05-14')).toEqual({ from: '2026-05-01', to: '2026-05-31' });
		expect(periodOf('quarter', '2026-05-14')).toEqual({ from: '2026-04-01', to: '2026-06-30' });
		expect(periodOf('year', '2026-05-14')).toEqual({ from: '2026-01-01', to: '2026-12-31' });
	});

	it('draws the exact quarter bounds at both ends of a quarter', () => {
		expect(periodOf('quarter', '2026-01-01')).toEqual({ from: '2026-01-01', to: '2026-03-31' });
		expect(periodOf('quarter', '2026-12-31')).toEqual({ from: '2026-10-01', to: '2026-12-31' });
	});

	it('ends a leap February on the 29th and a common February on the 28th', () => {
		expect(periodOf('month', '2028-02-10')).toEqual({ from: '2028-02-01', to: '2028-02-29' });
		expect(periodOf('month', '2027-02-10')).toEqual({ from: '2027-02-01', to: '2027-02-28' });
	});

	it('starts the fiscal year on the start month and runs it twelve months', () => {
		const april = { fiscalYearStartMonth: 4 };
		expect(periodOf('fiscal-year', '2026-05-14', april)).toEqual({ from: '2026-04-01', to: '2027-03-31' });
		expect(periodOf('fiscal-year', '2026-03-31', april)).toEqual({ from: '2025-04-01', to: '2026-03-31' });
		expect(periodOf('fiscal-year', '2026-04-01', april)).toEqual({ from: '2026-04-01', to: '2027-03-31' });
	});

	it('takes the calendar year as the fiscal year when it starts in January', () => {
		expect(periodOf('fiscal-year', '2026-05-14')).toEqual(periodOf('year', '2026-05-14'));
	});

	it('refuses an anchor that is not a real day, naming it', () => {
		expect(() => periodOf('month', '2026-02-30')).toThrow(RangeError);
		expect(() => periodOf('month', '2026-02-30')).toThrow('2026-02-30');
		expect(() => periodOf('month', 'May 14')).toThrow(RangeError);
	});

	it('refuses a fiscal start month outside 1 to 12', () => {
		expect(() => periodOf('fiscal-year', '2026-05-14', { fiscalYearStartMonth: 0 })).toThrow(RangeError);
		expect(() => periodOf('fiscal-year', '2026-05-14', { fiscalYearStartMonth: 13 })).toThrow(RangeError);
		expect(() => periodOf('fiscal-year', '2026-05-14', { fiscalYearStartMonth: 1.5 })).toThrow(RangeError);
	});
});

describe('shiftPeriod', () => {
	it('steps a month across a year end both ways', () => {
		const december: Period = { from: '2026-12-01', to: '2026-12-31' };
		expect(shiftPeriod(december, 'month', 1)).toEqual({ from: '2027-01-01', to: '2027-01-31' });
		expect(shiftPeriod({ from: '2026-01-01', to: '2026-01-31' }, 'month', -1)).toEqual({
			from: '2025-12-01',
			to: '2025-12-31'
		});
	});

	it('steps a quarter and a year by their length', () => {
		expect(shiftPeriod({ from: '2026-10-01', to: '2026-12-31' }, 'quarter', 1)).toEqual({
			from: '2027-01-01',
			to: '2027-03-31'
		});
		expect(shiftPeriod({ from: '2026-01-01', to: '2026-03-31' }, 'quarter', -1)).toEqual({
			from: '2025-10-01',
			to: '2025-12-31'
		});
		expect(shiftPeriod({ from: '2026-01-01', to: '2026-12-31' }, 'year', 1)).toEqual({
			from: '2027-01-01',
			to: '2027-12-31'
		});
	});

	it('keeps a fiscal year on its start month', () => {
		expect(shiftPeriod({ from: '2026-04-01', to: '2027-03-31' }, 'fiscal-year', -1)).toEqual({
			from: '2025-04-01',
			to: '2026-03-31'
		});
	});

	it('returns the same period for zero steps', () => {
		expect(shiftPeriod(may2026, 'month', 0)).toEqual(may2026);
	});

	it('refuses a period that is not whole calendar months', () => {
		expect(() => shiftPeriod({ from: '2026-05-03', to: '2026-05-31' }, 'month', 1)).toThrow(RangeError);
		expect(() => shiftPeriod({ from: '2026-05-01', to: '2026-05-30' }, 'month', 1)).toThrow(RangeError);
	});

	it('refuses a step count that is not a whole number', () => {
		expect(() => shiftPeriod(may2026, 'month', 0.5)).toThrow(RangeError);
	});
});

describe('comparisonOf', () => {
	it('takes the same number of months before a period of whole months', () => {
		expect(comparisonOf(may2026, 'previous-period')).toEqual({ from: '2026-04-01', to: '2026-04-30' });
		expect(comparisonOf({ from: '2026-04-01', to: '2026-06-30' }, 'previous-period')).toEqual({
			from: '2026-01-01',
			to: '2026-03-31'
		});
		expect(comparisonOf({ from: '2027-01-01', to: '2027-12-31' }, 'previous-period')).toEqual({
			from: '2026-01-01',
			to: '2026-12-31'
		});
		expect(comparisonOf({ from: '2026-04-01', to: '2027-03-31' }, 'previous-period')).toEqual({
			from: '2025-04-01',
			to: '2026-03-31'
		});
	});

	it('takes the same number of days before a range that is not whole months', () => {
		expect(comparisonOf({ from: '2026-05-04', to: '2026-05-31' }, 'previous-period')).toEqual({
			from: '2026-04-06',
			to: '2026-05-03'
		});
	});

	it('crosses a year end and a leap day for the previous period', () => {
		expect(comparisonOf({ from: '2027-01-01', to: '2027-01-10' }, 'previous-period')).toEqual({
			from: '2026-12-22',
			to: '2026-12-31'
		});
		expect(comparisonOf({ from: '2028-03-01', to: '2028-03-01' }, 'previous-period')).toEqual({
			from: '2028-02-29',
			to: '2028-02-29'
		});
	});

	it('moves the same period back one year', () => {
		expect(comparisonOf({ from: '2028-01-01', to: '2028-12-31' }, 'same-period-last-year')).toEqual({
			from: '2027-01-01',
			to: '2027-12-31'
		});
	});

	it('clamps 29 February to 28 February in a year without it', () => {
		expect(comparisonOf({ from: '2028-02-01', to: '2028-02-29' }, 'same-period-last-year')).toEqual({
			from: '2027-02-01',
			to: '2027-02-28'
		});
		expect(comparisonOf({ from: '2028-02-29', to: '2028-02-29' }, 'same-period-last-year')).toEqual({
			from: '2027-02-28',
			to: '2027-02-28'
		});
	});

	it('refuses a period that ends before it starts', () => {
		expect(() => comparisonOf({ from: '2026-06-10', to: '2026-06-01' }, 'previous-period')).toThrow(RangeError);
	});
});

describe('isCalendarDay', () => {
	it('accepts a real day and refuses one that does not exist or does not parse', () => {
		expect(isCalendarDay('2028-02-29')).toBe(true);
		expect(isCalendarDay('2026-02-29')).toBe(false);
		expect(isCalendarDay('2026-13-01')).toBe(false);
		expect(isCalendarDay('')).toBe(false);
		expect(isCalendarDay('2026-5-1')).toBe(false);
	});
});

describe('isSamePeriod and periodCoveredBy', () => {
	it('compares two periods by both days', () => {
		expect(isSamePeriod(may2026, { from: '2026-05-01', to: '2026-05-31' })).toBe(true);
		expect(isSamePeriod(may2026, { from: '2026-05-01', to: '2026-05-30' })).toBe(false);
	});

	it('counts a period that shares both outer days as covered, and one that runs past them as not', () => {
		const year: Period = { from: '2026-01-01', to: '2026-12-31' };
		expect(periodCoveredBy(may2026, year)).toBe(true);
		expect(periodCoveredBy(year, year)).toBe(true);
		expect(periodCoveredBy({ from: '2026-12-31', to: '2027-01-01' }, year)).toBe(false);
	});

	it('refuses a day that does not parse', () => {
		expect(() => periodCoveredBy({ from: '2026-02-31', to: '2026-03-01' }, may2026)).toThrow(RangeError);
	});
});
