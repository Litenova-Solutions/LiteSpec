import { describe, expect, it } from 'vitest';
import {
	addDays,
	addMonths,
	daysFrom,
	dayKeyOf,
	itemsByDay,
	monthGridOf,
	overflowOf,
	stepAnchor,
	timeTextOf,
	weekOf,
	weekdayOf,
	type CalendarItem
} from '#blocks/calendar-helpers.js';

// Expected dates come from the calendar: 2026-12-10 is a Thursday, 2026-12-01 a Tuesday, 2026-11-30 a Monday.

describe('addDays and weekdayOf', () => {
	it('crosses month, year and leap-day boundaries', () => {
		expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
		expect(addDays('2028-02-28', 1)).toBe('2028-02-29');
		expect(addDays('2027-02-28', 1)).toBe('2027-03-01');
		expect(addDays('2026-12-10', -10)).toBe('2026-11-30');
	});

	it('rejects a date that does not exist and a day count that is not whole', () => {
		expect(() => addDays('2027-02-29', 1)).toThrow(RangeError);
		expect(() => addDays('2026-12-10', 1.5)).toThrow(RangeError);
	});

	it('reads the weekday with Sunday as 0', () => {
		expect(weekdayOf('2026-12-10')).toBe(4);
		expect(weekdayOf('2026-12-06')).toBe(0);
	});
});

describe('addMonths and stepAnchor', () => {
	it('clamps a day past the end of the target month', () => {
		expect(addMonths('2027-01-31', 1)).toBe('2027-02-28');
		expect(addMonths('2028-01-31', 1)).toBe('2028-02-29');
	});

	it('moves across years in both directions', () => {
		expect(addMonths('2026-12-10', 2)).toBe('2027-02-10');
		expect(addMonths('2026-12-10', -12)).toBe('2025-12-10');
	});

	it('steps a month view by months and the week and agenda views by seven days', () => {
		expect(stepAnchor('2026-01-31', 'month', 1)).toBe('2026-02-28');
		expect(stepAnchor('2026-12-10', 'week', -1)).toBe('2026-12-03');
		expect(stepAnchor('2026-12-10', 'agenda', 1)).toBe('2026-12-17');
	});

	it('rejects a step count that is not whole', () => {
		expect(() => stepAnchor('2026-12-10', 'month', 0.5)).toThrow(RangeError);
	});
});

describe('weekOf and daysFrom', () => {
	it('starts the week on the chosen weekday', () => {
		expect(weekOf('2026-12-10', 1)).toEqual([
			'2026-12-07',
			'2026-12-08',
			'2026-12-09',
			'2026-12-10',
			'2026-12-11',
			'2026-12-12',
			'2026-12-13'
		]);
		expect(weekOf('2026-12-10', 0)[0]).toBe('2026-12-06');
	});

	it('returns the anchor and the days after it, and nothing for a count of zero', () => {
		expect(daysFrom('2026-12-10', 3)).toEqual(['2026-12-10', '2026-12-11', '2026-12-12']);
		expect(daysFrom('2026-12-10', 0)).toEqual([]);
		expect(() => daysFrom('2026-12-10', -1)).toThrow(RangeError);
	});
});

describe('monthGridOf', () => {
	it('pads the first and last week with the neighbouring days, Monday first', () => {
		const weeks = monthGridOf('2026-12-10', 1);
		expect(weeks).toHaveLength(5);
		expect(weeks.every((week) => week.length === 7)).toBe(true);
		expect(weeks[0]?.[0]).toEqual({ date: '2026-11-30', inMonth: false });
		expect(weeks[4]?.[6]).toEqual({ date: '2027-01-03', inMonth: false });
		expect(weeks.flat().filter((cell) => cell.inMonth)).toHaveLength(31);
	});

	it('draws four weeks when the month fits exactly, Sunday first', () => {
		const weeks = monthGridOf('2026-02-14', 0);
		expect(weeks).toHaveLength(4);
		expect(weeks[0]?.[0]).toEqual({ date: '2026-02-01', inMonth: true });
	});

	it('draws six weeks at most', () => {
		expect(monthGridOf('2026-08-01', 0)).toHaveLength(6);
	});
});

describe('dayKeyOf and timeTextOf', () => {
	it('reads an instant on the day of its zone, not of its text', () => {
		expect(dayKeyOf('2026-12-10T23:30:00+01:00', 'UTC')).toBe('2026-12-10');
		expect(dayKeyOf('2026-12-10T23:30:00Z', 'Australia/Sydney')).toBe('2026-12-11');
		expect(dayKeyOf('2026-12-10', 'Australia/Sydney')).toBe('2026-12-10');
	});

	it('rejects text that is neither an instant nor a date', () => {
		expect(() => dayKeyOf('not a date', 'UTC')).toThrow(RangeError);
		expect(() => dayKeyOf('2026-02-30', 'UTC')).toThrow(RangeError);
	});

	it('writes the wall-clock time in the zone', () => {
		expect(timeTextOf('2026-12-10T19:00:00+01:00', 'Europe/Amsterdam', 'en-GB')).toBe('19:00');
		expect(timeTextOf('2026-12-10T14:30:00Z', 'Australia/Sydney', 'en-GB')).toBe('01:30');
	});
});

describe('itemsByDay', () => {
	const trip: CalendarItem = { id: 'exp-trip', title: 'Trip to Utrecht', start: '2026-12-08', end: '2026-12-10', allDay: true };
	const due: CalendarItem = { id: 'exp-due', title: 'Reimbursement due', start: '2026-12-10', allDay: true };
	const talk: CalendarItem = { id: 'lib-talk', title: 'Author talk', start: '2026-12-10T19:00:00+01:00', end: '2026-12-10T20:30:00+01:00' };
	const statement: CalendarItem = { id: 'exp-statement', title: 'Card statement', start: '2026-12-10T23:00:00+01:00' };
	const exhibition: CalendarItem = { id: 'lib-exhibition', title: 'Exhibition', start: '2026-12-05T00:00:00+01:00', end: '2026-12-07T00:00:00+01:00' };
	const days = ['2026-12-05', '2026-12-06', '2026-12-07', '2026-12-08', '2026-12-09', '2026-12-10', '2026-12-11'];

	it('shows a multi-day item on every day it covers and no other', () => {
		const byDay = itemsByDay([trip], days, 'Europe/Amsterdam');
		expect(byDay.get('2026-12-07')?.map((item) => item.id)).toEqual([]);
		expect(byDay.get('2026-12-08')?.map((item) => item.id)).toEqual(['exp-trip']);
		expect(byDay.get('2026-12-10')?.map((item) => item.id)).toEqual(['exp-trip']);
		expect(byDay.get('2026-12-11')?.map((item) => item.id)).toEqual([]);
	});

	it('does not show a timed item that ends at midnight on the day it ends', () => {
		const byDay = itemsByDay([exhibition], days, 'Europe/Amsterdam');
		expect(byDay.get('2026-12-06')?.map((item) => item.id)).toEqual(['lib-exhibition']);
		expect(byDay.get('2026-12-07')?.map((item) => item.id)).toEqual([]);
	});

	it('sorts all-day items first, then by start and id', () => {
		const byDay = itemsByDay([statement, talk, due, trip], days, 'Europe/Amsterdam');
		expect(byDay.get('2026-12-10')?.map((item) => item.id)).toEqual(['exp-trip', 'exp-due', 'lib-talk', 'exp-statement']);
	});

	it('places a timed item on the day of its zone', () => {
		const sydneyCall: CalendarItem = { id: 'tz-kickoff', title: 'Kickoff', start: '2026-12-10T14:30:00Z' };
		const byDay = itemsByDay([sydneyCall], days, 'Australia/Sydney');
		expect(byDay.get('2026-12-10')).toEqual([]);
		expect(byDay.get('2026-12-11')?.map((item) => item.id)).toEqual(['tz-kickoff']);
	});

	it('returns an empty list for each day when there are no items, and no days when none are asked for', () => {
		expect(itemsByDay([], ['2026-07-01'], 'UTC').get('2026-07-01')).toEqual([]);
		expect(itemsByDay([trip], [], 'UTC').size).toBe(0);
	});

	it('throws a RangeError naming the item whose end is before its start or whose start is unreadable', () => {
		const backwards: CalendarItem = { id: 'exp-backwards', title: 'Backwards', start: '2026-12-10', end: '2026-12-09', allDay: true };
		expect(() => itemsByDay([backwards], days, 'UTC')).toThrow(/exp-backwards/);
		const unreadable: CalendarItem = { id: 'exp-unreadable', title: 'Unreadable', start: 'soon' };
		expect(() => itemsByDay([unreadable], days, 'UTC')).toThrow(/exp-unreadable/);
	});
});

describe('overflowOf', () => {
	const four: CalendarItem[] = ['a', 'b', 'c', 'd'].map((id) => ({ id, title: id, start: '2026-12-10' }));

	it('holds back the items past the limit and counts them', () => {
		const result = overflowOf(four, 2);
		expect(result.shown.map((item) => item.id)).toEqual(['a', 'b']);
		expect(result.hidden).toBe(2);
	});

	it('holds back every item at a limit of zero and none when the limit is larger', () => {
		expect(overflowOf(four, 0)).toEqual({ shown: [], hidden: 4 });
		expect(overflowOf(four, 9)).toEqual({ shown: four, hidden: 0 });
	});

	it('rejects a limit that is negative or not whole', () => {
		expect(() => overflowOf(four, -1)).toThrow(RangeError);
		expect(() => overflowOf(four, 1.5)).toThrow(RangeError);
	});
});
