import { CalendarDate } from '@internationalized/date';
import { describe, expect, it } from 'vitest';
import {
	calendarSelectionIso,
	dateFormatPattern,
	formatTypedDate,
	isWithinBounds,
	localeIsDayFirst,
	orderRange,
	parseIsoDate,
	parseTypedDate,
	stepTypedDate,
	strictCalendarDate,
	typedValueState
} from '#blocks/date-input-helpers.js';

// Expected values come from the calendar: 2028 is a leap year, 2026 is not, April has 30 days.
// Where a number above 12 sits in the month place, it can only be a day.
const minBound = parseIsoDate('2026-01-01');
const maxBound = parseIsoDate('2026-12-31');

describe('strictCalendarDate', () => {
	it('accepts a leap day in a leap year (positive)', () => {
		expect(strictCalendarDate(2028, 2, 29)?.toString()).toBe('2028-02-29');
	});

	it('refuses a leap day in a common year (negative)', () => {
		expect(strictCalendarDate(2026, 2, 29)).toBeUndefined();
	});

	it('refuses the 31st of a 30-day month (boundary)', () => {
		expect(strictCalendarDate(2026, 4, 31)).toBeUndefined();
	});

	it('refuses a month above 12 and a fractional day (negative)', () => {
		expect(strictCalendarDate(2026, 13, 1)).toBeUndefined();
		expect(strictCalendarDate(2026, 1, 1.5)).toBeUndefined();
	});
});

describe('parseIsoDate', () => {
	it('reads YYYY-MM-DD (positive)', () => {
		expect(parseIsoDate('2026-03-15')?.toString()).toBe('2026-03-15');
	});

	it('reads a one-digit month and day (boundary)', () => {
		expect(parseIsoDate('2026-3-5')?.toString()).toBe('2026-03-05');
	});

	it('refuses an impossible ISO day and an empty value (negative)', () => {
		expect(parseIsoDate('2026-02-31')).toBeUndefined();
		expect(parseIsoDate('')).toBeUndefined();
		expect(parseIsoDate(undefined)).toBeUndefined();
	});
});

describe('parseTypedDate', () => {
	it('reads a day-first date in a day-first locale (positive)', () => {
		expect(parseTypedDate('15/03/2026', true)?.toString()).toBe('2026-03-15');
	});

	it('reads dots and dashes as separators too (positive)', () => {
		expect(parseTypedDate('15.03.2026', true)?.toString()).toBe('2026-03-15');
		expect(parseTypedDate('15-03-2026', true)?.toString()).toBe('2026-03-15');
	});

	it('reads an ambiguous date in the locale order (boundary)', () => {
		expect(parseTypedDate('03/04/2026', true)?.toString()).toBe('2026-04-03');
		expect(parseTypedDate('03/04/2026', false)?.toString()).toBe('2026-03-04');
	});

	it('reads a month-first date when the first part cannot be a month (wrong order)', () => {
		expect(parseTypedDate('15/03/2026', false)?.toString()).toBe('2026-03-15');
	});

	it('reads the leap day only in a leap year (leap day boundary)', () => {
		expect(parseTypedDate('29/02/2028', true)?.toString()).toBe('2028-02-29');
		expect(parseTypedDate('29/02/2026', true)).toBeUndefined();
	});

	it('reads the last day of a 30-day month and refuses the 31st (end of month)', () => {
		expect(parseTypedDate('30/04/2026', true)?.toString()).toBe('2026-04-30');
		expect(parseTypedDate('31/04/2026', true)).toBeUndefined();
		expect(parseTypedDate('31/12/2026', true)?.toString()).toBe('2026-12-31');
	});

	it('refuses an impossible ISO date instead of clamping it (negative)', () => {
		expect(parseTypedDate('2026-02-31', true)).toBeUndefined();
		expect(parseTypedDate('2026-13-01', true)).toBeUndefined();
	});

	it('refuses a day or month of zero and a month above 12 (boundary)', () => {
		expect(parseTypedDate('00/01/2026', true)).toBeUndefined();
		expect(parseTypedDate('13/13/2026', true)).toBeUndefined();
	});

	it('refuses text and a year-first slash form (wrong format)', () => {
		expect(parseTypedDate('March 15, 2026', true)).toBeUndefined();
		expect(parseTypedDate('2026/03/15', true)).toBeUndefined();
	});

	it('refuses empty and blank input (empty)', () => {
		expect(parseTypedDate('', true)).toBeUndefined();
		expect(parseTypedDate('   ', false)).toBeUndefined();
	});
});

describe('dateFormatPattern', () => {
	it('gives the day-first pattern for a UK locale (positive)', () => {
		expect(dateFormatPattern('en-GB')).toBe('DD/MM/YYYY');
	});

	it('gives the month-first pattern for a US locale (positive)', () => {
		expect(dateFormatPattern('en-US')).toBe('MM/DD/YYYY');
	});

	it('keeps the locale separator (boundary)', () => {
		expect(dateFormatPattern('de-DE')).toBe('DD.MM.YYYY');
	});

	it('falls back to ISO for a locale tag the runtime refuses (negative)', () => {
		expect(dateFormatPattern('not a locale!!')).toBe('YYYY-MM-DD');
	});
});

describe('localeIsDayFirst', () => {
	it('is true for a day-first locale and false for month-first and year-first (positive, negative)', () => {
		expect(localeIsDayFirst('en-GB')).toBe(true);
		expect(localeIsDayFirst('en-US')).toBe(false);
		expect(localeIsDayFirst('ja-JP')).toBe(false);
	});
});

describe('formatTypedDate', () => {
	it('writes the day first in a UK locale (positive)', () => {
		expect(formatTypedDate(new CalendarDate(2026, 3, 5), 'en-GB', true)).toBe('05/03/2026');
	});

	it('writes the month first in a US locale (positive)', () => {
		expect(formatTypedDate(new CalendarDate(2026, 3, 5), 'en-US', false)).toBe('03/05/2026');
	});

	it('writes the leap day in its own format and reads it back (boundary)', () => {
		const leapDay = new CalendarDate(2028, 2, 29);
		const text = formatTypedDate(leapDay, 'en-GB', true);
		expect(text).toBe('29/02/2028');
		expect(parseTypedDate(text, true)?.toString()).toBe('2028-02-29');
	});

	it('falls back to ISO when the locale is refused (negative)', () => {
		expect(formatTypedDate(new CalendarDate(2026, 3, 5), 'not a locale!!', true)).toBe(
			'2026-03-05'
		);
	});
});

describe('isWithinBounds', () => {
	it('accepts the first and last allowed day (min and max boundary)', () => {
		expect(isWithinBounds(new CalendarDate(2026, 1, 1), minBound, maxBound)).toBe(true);
		expect(isWithinBounds(new CalendarDate(2026, 12, 31), minBound, maxBound)).toBe(true);
	});

	it('refuses the day before the minimum and the day after the maximum (negative)', () => {
		expect(isWithinBounds(new CalendarDate(2025, 12, 31), minBound, maxBound)).toBe(false);
		expect(isWithinBounds(new CalendarDate(2027, 1, 1), minBound, maxBound)).toBe(false);
	});

	it('accepts any date when no bound is set (open bounds)', () => {
		expect(isWithinBounds(new CalendarDate(1999, 6, 1), undefined, undefined)).toBe(true);
	});
});

describe('typedValueState', () => {
	it('is empty for an empty value (empty)', () => {
		expect(typedValueState('', true, minBound, maxBound)).toBe('empty');
	});

	it('is valid inside the bounds, including both edges (positive, boundary)', () => {
		expect(typedValueState('2026-03-15', true, minBound, maxBound)).toBe('valid');
		expect(typedValueState('2026-01-01', true, minBound, maxBound)).toBe('valid');
		expect(typedValueState('2026-12-31', true, minBound, maxBound)).toBe('valid');
	});

	it('is invalid outside the bounds (negative)', () => {
		expect(typedValueState('2025-06-01', true, minBound, maxBound)).toBe('invalid');
		expect(typedValueState('2027-01-01', true, minBound, maxBound)).toBe('invalid');
	});

	it('is invalid for text and for an impossible date (wrong format, impossible date)', () => {
		expect(typedValueState('banana', true, minBound, maxBound)).toBe('invalid');
		expect(typedValueState('31/02/2026', true, minBound, maxBound)).toBe('invalid');
	});
});

describe('stepTypedDate', () => {
	it('steps one day forward inside the bounds (positive)', () => {
		expect(stepTypedDate(new CalendarDate(2026, 3, 15), 1, minBound, maxBound)?.toString()).toBe(
			'2026-03-16'
		);
	});

	it('rolls over the end of a 28-day February into March (end of month)', () => {
		expect(stepTypedDate(new CalendarDate(2026, 2, 28), 1, minBound, maxBound)?.toString()).toBe(
			'2026-03-01'
		);
	});

	it('lands on the leap day after a leap-year February 28 (leap day)', () => {
		expect(stepTypedDate(new CalendarDate(2028, 2, 28), 1, undefined, undefined)?.toString()).toBe(
			'2028-02-29'
		);
	});

	it('stops at the maximum and the minimum (boundary, negative)', () => {
		expect(stepTypedDate(new CalendarDate(2026, 12, 30), 1, minBound, maxBound)?.toString()).toBe(
			'2026-12-31'
		);
		expect(stepTypedDate(new CalendarDate(2026, 12, 31), 1, minBound, maxBound)).toBeUndefined();
		expect(stepTypedDate(new CalendarDate(2026, 1, 1), -1, minBound, maxBound)).toBeUndefined();
	});

	it('has nothing to step from when there is no base date (empty)', () => {
		expect(stepTypedDate(undefined, 1, minBound, maxBound)).toBeUndefined();
	});
});

describe('orderRange', () => {
	it('keeps a range already in calendar order (positive)', () => {
		expect(orderRange('2026-03-01', '2026-03-20')).toEqual({
			start: '2026-03-01',
			end: '2026-03-20',
			swapped: false
		});
	});

	it('swaps a reversed range and reports it (negative)', () => {
		expect(orderRange('2026-03-20', '2026-03-02')).toEqual({
			start: '2026-03-02',
			end: '2026-03-20',
			swapped: true
		});
	});

	it('keeps a one-day range where start equals end (boundary)', () => {
		expect(orderRange('2026-03-02', '2026-03-02')).toEqual({
			start: '2026-03-02',
			end: '2026-03-02',
			swapped: false
		});
	});

	it('never swaps when an edge is empty (empty)', () => {
		expect(orderRange('2026-03-05', '')).toEqual({ start: '2026-03-05', end: '', swapped: false });
		expect(orderRange('', '')).toEqual({ start: '', end: '', swapped: false });
	});
});

describe('calendarSelectionIso', () => {
	it('gives the ISO date of the day the popover selected (positive)', () => {
		expect(calendarSelectionIso(new CalendarDate(2026, 3, 15))).toBe('2026-03-15');
	});

	it('keeps the leap day from a selection (boundary)', () => {
		expect(calendarSelectionIso(new CalendarDate(2028, 2, 29))).toBe('2028-02-29');
	});

	it('gives nothing when the calendar reports no selection (negative)', () => {
		expect(calendarSelectionIso(undefined)).toBeUndefined();
	});
});
