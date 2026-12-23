// Pure helpers of the CalendarView item: calendar-date arithmetic on YYYY-MM-DD text,
// the day an instant falls on in an IANA zone, and the items of each day.
// Calendar dates are counted in UTC days, so no local time zone changes a day.

import type { StatusTone } from './status-tone.js';

export type CalendarViewId = 'month' | 'week' | 'agenda';

/** A weekday as Date reads it: 0 is Sunday, 6 is Saturday. */
export type Weekday = 0 | 1 | 2 | 3 | 4 | 5 | 6;

/**
 * One dated item. `start` and `end` are ISO 8601 instants with an offset, or YYYY-MM-DD when `allDay`.
 * An all-day `end` is the last day the item covers, inclusive.
 */
export interface CalendarItem {
	id: string;
	title: string;
	start: string;
	end?: string | undefined;
	allDay?: boolean | undefined;
	tone?: StatusTone | undefined;
	href?: string | undefined;
}

/** One day of a month grid. `inMonth` is false for the days that pad the first and last weeks. */
export interface CalendarCell {
	date: string;
	inMonth: boolean;
}

const DATE_PATTERN = /^(\d{4})-(\d{2})-(\d{2})$/;
const DAY_MS = 86_400_000;

/** The day number of a calendar date, counted from 1970-01-01 in UTC. Throws a RangeError for text that is not a real date. */
function dayNumberOf(date: string): number {
	const match = DATE_PATTERN.exec(date);
	if (match === null) throw new RangeError(`calendar date is not YYYY-MM-DD: ${date}`);
	const ms = Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
	if (Number.isNaN(ms) || new Date(ms).toISOString().slice(0, 10) !== date) {
		throw new RangeError(`calendar date does not exist: ${date}`);
	}
	return ms / DAY_MS;
}

function dateOfDayNumber(day: number): string {
	return new Date(day * DAY_MS).toISOString().slice(0, 10);
}

/**
 * Adds whole days to a calendar date.
 * @param date a YYYY-MM-DD date.
 * @param days the number of days; negative counts back.
 * @returns the date that many days later, such as 2026-12-31 plus one day is 2027-01-01.
 */
export function addDays(date: string, days: number): string {
	if (!Number.isInteger(days)) throw new RangeError(`day count is not an integer: ${days}`);
	return dateOfDayNumber(dayNumberOf(date) + days);
}

/**
 * The weekday of a calendar date.
 * @param date a YYYY-MM-DD date.
 * @returns 0 for Sunday through 6 for Saturday.
 */
export function weekdayOf(date: string): Weekday {
	return new Date(dayNumberOf(date) * DAY_MS).getUTCDay() as Weekday;
}

/**
 * Adds whole months to a calendar date. A day past the end of the target month moves to its last day.
 * @param date a YYYY-MM-DD date.
 * @param months the number of months; negative counts back.
 * @returns the date in the target month, such as 2027-02-28 for 2027-01-31 plus one month.
 */
export function addMonths(date: string, months: number): string {
	if (!Number.isInteger(months)) throw new RangeError(`month count is not an integer: ${months}`);
	dayNumberOf(date);
	const year = Number(date.slice(0, 4));
	const month = Number(date.slice(5, 7)) - 1;
	const day = Number(date.slice(8, 10));
	const index = year * 12 + month + months;
	const targetYear = Math.floor(index / 12);
	const targetMonth = index - targetYear * 12;
	const lastDay = new Date(Date.UTC(targetYear, targetMonth + 1, 0)).getUTCDate();
	const pad = (n: number, width: number) => String(n).padStart(width, '0');
	return `${pad(targetYear, 4)}-${pad(targetMonth + 1, 2)}-${pad(Math.min(day, lastDay), 2)}`;
}

/** The first and last calendar date of a date's month. */
export function monthBoundsOf(date: string): { first: string; last: string } {
	dayNumberOf(date);
	const first = `${date.slice(0, 7)}-01`;
	return { first, last: addDays(addMonths(first, 1), -1) };
}

/**
 * The seven days of the week that holds the anchor date.
 * @param anchor a YYYY-MM-DD date.
 * @param weekStart the first day of the week, 0 for Sunday through 6 for Saturday.
 * @returns seven YYYY-MM-DD dates, the first on weekStart and the last six days later.
 */
export function weekOf(anchor: string, weekStart: Weekday): string[] {
	const back = (weekdayOf(anchor) - weekStart + 7) % 7;
	const first = addDays(anchor, -back);
	return Array.from({ length: 7 }, (_, index) => addDays(first, index));
}

/**
 * The calendar dates from the anchor onward.
 * @param anchor a YYYY-MM-DD date.
 * @param count how many dates to return, a whole number from 0 up.
 * @returns the anchor and the days after it, count of them.
 */
export function daysFrom(anchor: string, count: number): string[] {
	if (!Number.isInteger(count) || count < 0) throw new RangeError(`day count is not a whole number from 0: ${count}`);
	return Array.from({ length: count }, (_, index) => addDays(anchor, index));
}

/**
 * The weeks of the month grid that holds the anchor date: whole weeks from the week of the first day to the week of the last.
 * @param anchor a YYYY-MM-DD date in the month.
 * @param weekStart the first day of each week, 0 for Sunday through 6 for Saturday.
 * @returns four to six weeks of seven cells. Cells outside the anchor's month have `inMonth` false.
 */
export function monthGridOf(anchor: string, weekStart: Weekday): CalendarCell[][] {
	const { first, last } = monthBoundsOf(anchor);
	const gridStart = addDays(first, -((weekdayOf(first) - weekStart + 7) % 7));
	const gridEnd = addDays(last, (6 - ((weekdayOf(last) - weekStart + 7) % 7)));
	const month = anchor.slice(0, 7);
	const cells: CalendarCell[] = [];
	for (let day = dayNumberOf(gridStart); day <= dayNumberOf(gridEnd); day += 1) {
		const date = dateOfDayNumber(day);
		cells.push({ date, inMonth: date.startsWith(month) });
	}
	const weeks: CalendarCell[][] = [];
	for (let index = 0; index < cells.length; index += 7) weeks.push(cells.slice(index, index + 7));
	return weeks;
}

/**
 * The date a view moves to when stepped. A month view steps by months; a week and an agenda step by seven days.
 * @param anchor a YYYY-MM-DD date.
 * @param view the view being moved.
 * @param steps the number of steps; negative moves back.
 * @returns the new anchor date.
 */
export function stepAnchor(anchor: string, view: CalendarViewId, steps: number): string {
	if (!Number.isInteger(steps)) throw new RangeError(`step count is not an integer: ${steps}`);
	return view === 'month' ? addMonths(anchor, steps) : addDays(anchor, 7 * steps);
}

const zoneFormatters = new Map<string, Intl.DateTimeFormat>();

function zoneFormatterOf(timeZone: string): Intl.DateTimeFormat {
	let formatter = zoneFormatters.get(timeZone);
	if (formatter === undefined) {
		formatter = new Intl.DateTimeFormat('en-US', {
			timeZone,
			year: 'numeric',
			month: '2-digit',
			day: '2-digit',
			hour: '2-digit',
			minute: '2-digit',
			second: '2-digit',
			hourCycle: 'h23',
		});
		zoneFormatters.set(timeZone, formatter);
	}
	return formatter;
}

/** The calendar date and the wall-clock time of an instant in a zone. */
function wallClockOf(instant: string, timeZone: string): { date: string; time: string } {
	if (Number.isNaN(Date.parse(instant))) throw new RangeError(`calendar instant is not ISO 8601: ${instant}`);
	const parts = zoneFormatterOf(timeZone).formatToParts(new Date(instant));
	const part = (type: Intl.DateTimeFormatPartTypes) => parts.find((entry) => entry.type === type)?.value ?? '';
	return {
		date: `${part('year')}-${part('month')}-${part('day')}`,
		time: `${part('hour')}:${part('minute')}:${part('second')}`,
	};
}

/**
 * The calendar day an instant falls on in an IANA time zone.
 * @param instant an ISO 8601 instant with an offset, or a YYYY-MM-DD date that is returned as it is.
 * @param timeZone an IANA zone name such as Europe/Amsterdam.
 * @returns the YYYY-MM-DD day in that zone. Throws a RangeError for text that is neither.
 */
export function dayKeyOf(instant: string, timeZone: string): string {
	if (DATE_PATTERN.test(instant)) {
		dayNumberOf(instant);
		return instant;
	}
	return wallClockOf(instant, timeZone).date;
}

/**
 * The wall-clock time of an instant in an IANA time zone, such as 09:30.
 * @param instant an ISO 8601 instant with an offset.
 * @param timeZone an IANA zone name.
 * @param locale the locale of the digits and separators.
 * @returns the hour and minute in that zone. Throws a RangeError when the instant does not parse.
 */
export function timeTextOf(instant: string, timeZone: string, locale: string): string {
	if (Number.isNaN(Date.parse(instant))) throw new RangeError(`calendar instant is not ISO 8601: ${instant}`);
	return new Intl.DateTimeFormat(locale, { timeZone, hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(
		new Date(instant)
	);
}

/**
 * The first day an item covers.
 * @param item the item; its start decides the day.
 * @param timeZone the zone a timed start is read in.
 * @returns the YYYY-MM-DD day. Throws a RangeError naming the item when its start has no date.
 */
export function startDayOf(item: CalendarItem, timeZone: string): string {
	try {
		return item.allDay === true ? checkedDate(item.start) : dayKeyOf(item.start, timeZone);
	} catch (error) {
		throw new RangeError(`calendar item ${item.id} has no valid start: ${(error as Error).message}`);
	}
}

function checkedDate(date: string): string {
	dayNumberOf(date);
	return date;
}

/**
 * The last day an item covers. A timed item that ends exactly at midnight does not cover the day it ends on.
 * @param item the item.
 * @param timeZone the zone a timed end is read in.
 * @returns the YYYY-MM-DD day. Throws a RangeError naming the item when the end is missing, unreadable or before the start.
 */
export function endDayOf(item: CalendarItem, timeZone: string): string {
	const start = startDayOf(item, timeZone);
	if (item.end === undefined) return start;
	let end: string;
	try {
		if (item.allDay === true) {
			end = checkedDate(item.end);
		} else {
			const wall = wallClockOf(item.end, timeZone);
			end = wall.date;
			if (end > start && wall.time === '00:00:00') end = addDays(end, -1);
		}
	} catch (error) {
		throw new RangeError(`calendar item ${item.id} has no valid end: ${(error as Error).message}`);
	}
	if (end < start) throw new RangeError(`calendar item ${item.id} ends before it starts`);
	return end;
}

// All-day items first, then by start, then by id, so the order is the same on every render.
function compareItems(a: CalendarItem, b: CalendarItem): number {
	if (a.allDay !== b.allDay) return a.allDay === true ? -1 : 1;
	const byStart = a.allDay === true ? (a.start < b.start ? -1 : a.start > b.start ? 1 : 0) : Date.parse(a.start) - Date.parse(b.start);
	if (byStart !== 0) return byStart;
	return a.id < b.id ? -1 : a.id > b.id ? 1 : 0;
}

/**
 * The items of each listed day. An item appears on every day it covers, and each day's list is sorted.
 * @param items the items in any order.
 * @param days the YYYY-MM-DD days to group.
 * @param timeZone the zone timed instants are read in.
 * @returns a map from each listed day to its items, an empty list for a day with none.
 * @throws RangeError naming the item whose start or end cannot be read.
 */
export function itemsByDay(items: readonly CalendarItem[], days: readonly string[], timeZone: string): Map<string, CalendarItem[]> {
	const byDay = new Map<string, CalendarItem[]>();
	for (const day of days) byDay.set(day, []);
	for (const item of items) {
		const first = startDayOf(item, timeZone);
		const last = endDayOf(item, timeZone);
		for (const day of days) {
			if (day >= first && day <= last) byDay.get(day)?.push(item);
		}
	}
	for (const list of byDay.values()) list.sort(compareItems);
	return byDay;
}

/**
 * Splits a day's items into the ones drawn and the number held back behind a "more" control.
 * @param dayItems the items of one day, in draw order.
 * @param limit how many to draw, a whole number from 0 up.
 * @returns the first `limit` items and the count of the rest.
 */
export function overflowOf(dayItems: readonly CalendarItem[], limit: number): { shown: CalendarItem[]; hidden: number } {
	if (!Number.isInteger(limit) || limit < 0) throw new RangeError(`limit is not a whole number from 0: ${limit}`);
	return { shown: dayItems.slice(0, limit), hidden: Math.max(0, dayItems.length - limit) };
}
