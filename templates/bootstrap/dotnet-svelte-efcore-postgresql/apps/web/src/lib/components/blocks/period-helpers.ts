// Pure calendar-period arithmetic of the PeriodPicker item. Days are YYYY-MM-DD text, and every step runs on whole
// months and day numbers in UTC integer math, so no local time zone or Date parsing moves a day.

/** A calendar period whose first and last days both count. Both are YYYY-MM-DD text. */
export interface Period {
	from: string;
	to: string;
}

/** A preset that names a whole calendar period from an anchor day. */
export type PeriodPreset = 'month' | 'quarter' | 'fiscal-year' | 'year';

/** A period a report compares with: the one just before, or the same period a year earlier. */
export type ComparisonKind = 'previous-period' | 'same-period-last-year';

/** Options of periodOf. The fiscal year starts on the first day of this month, 1 (January) to 12 (December). */
export interface PeriodOptions {
	fiscalYearStartMonth?: number;
}

interface CalendarDay {
	year: number;
	month: number;
	day: number;
}

const PRESET_MONTHS: Record<PeriodPreset, number> = {
	month: 1,
	quarter: 3,
	'fiscal-year': 12,
	year: 12
};

const DAY_PATTERN = /^(\d{4})-(\d{2})-(\d{2})$/;

function isLeapYear(year: number): boolean {
	return (year % 4 === 0 && year % 100 !== 0) || year % 400 === 0;
}

function daysInMonth(year: number, month: number): number {
	if (month === 2) return isLeapYear(year) ? 29 : 28;
	return month === 4 || month === 6 || month === 9 || month === 11 ? 30 : 31;
}

/** Reads a YYYY-MM-DD calendar day. Throws a RangeError naming the text when it is not a real day. */
function parseDay(text: string): CalendarDay {
	const parts = DAY_PATTERN.exec(text);
	if (parts === null) throw new RangeError(`Not a YYYY-MM-DD calendar day: "${text}"`);
	const year = Number(parts[1]);
	const month = Number(parts[2]);
	const day = Number(parts[3]);
	if (month < 1 || month > 12 || day < 1 || day > daysInMonth(year, month)) {
		throw new RangeError(`Not a YYYY-MM-DD calendar day: "${text}"`);
	}
	return { year, month, day };
}

function formatDay(value: CalendarDay): string {
	return `${String(value.year).padStart(4, '0')}-${String(value.month).padStart(2, '0')}-${String(value.day).padStart(2, '0')}`;
}

/** Absolute month number: year times twelve plus the zero-based month. */
function monthNumber(value: CalendarDay): number {
	return value.year * 12 + value.month - 1;
}

function firstDayOf(monthIndex: number): CalendarDay {
	const year = Math.floor(monthIndex / 12);
	return { year, month: monthIndex - year * 12 + 1, day: 1 };
}

function lastDayOf(monthIndex: number): CalendarDay {
	const first = firstDayOf(monthIndex);
	return { ...first, day: daysInMonth(first.year, first.month) };
}

/** Day number since 1970-01-01 (proleptic Gregorian), in integer arithmetic. */
function dayNumber(value: CalendarDay): number {
	const year = value.month <= 2 ? value.year - 1 : value.year;
	const era = Math.floor(year / 400);
	const yearOfEra = year - era * 400;
	const monthPart = value.month > 2 ? value.month - 3 : value.month + 9;
	const dayOfYear = Math.floor((153 * monthPart + 2) / 5) + value.day - 1;
	const dayOfEra = yearOfEra * 365 + Math.floor(yearOfEra / 4) - Math.floor(yearOfEra / 100) + dayOfYear;
	return era * 146097 + dayOfEra - 719468;
}

/** The calendar day of a day number from dayNumber. */
function dayOfNumber(number: number): CalendarDay {
	const shifted = number + 719468;
	const era = Math.floor(shifted / 146097);
	const dayOfEra = shifted - era * 146097;
	const yearOfEra = Math.floor(
		(dayOfEra - Math.floor(dayOfEra / 1460) + Math.floor(dayOfEra / 36524) - Math.floor(dayOfEra / 146096)) / 365
	);
	const dayOfYear = dayOfEra - (365 * yearOfEra + Math.floor(yearOfEra / 4) - Math.floor(yearOfEra / 100));
	const monthPart = Math.floor((5 * dayOfYear + 2) / 153);
	const day = dayOfYear - Math.floor((153 * monthPart + 2) / 5) + 1;
	const month = monthPart < 10 ? monthPart + 3 : monthPart - 9;
	const year = yearOfEra + era * 400 + (month <= 2 ? 1 : 0);
	return { year, month, day };
}

/**
 * The calendar period a preset names around an anchor day: the month, the calendar quarter, the fiscal year or the
 * calendar year that holds the anchor. A fiscal year runs twelve months from its start month.
 * @param preset the preset to name.
 * @param anchor the day the period holds, as YYYY-MM-DD (the caller passes today).
 * @param options the fiscal year start month, January by default.
 * @returns the first and last day of the period.
 * @throws RangeError naming the anchor when it is not a real day, or the start month when it is not 1 to 12.
 */
export function periodOf(preset: PeriodPreset, anchor: string, options: PeriodOptions = {}): Period {
	const day = parseDay(anchor);
	const startMonth = options.fiscalYearStartMonth ?? 1;
	if (!Number.isInteger(startMonth) || startMonth < 1 || startMonth > 12) {
		throw new RangeError(`Fiscal year start month must be 1 to 12, not ${startMonth}`);
	}
	const anchorMonth = monthNumber(day);
	let firstMonth: number;
	switch (preset) {
		case 'month':
			firstMonth = anchorMonth;
			break;
		case 'quarter':
			firstMonth = Math.floor(anchorMonth / 3) * 3;
			break;
		case 'year':
			firstMonth = Math.floor(anchorMonth / 12) * 12;
			break;
		case 'fiscal-year':
			firstMonth = Math.floor((anchorMonth - (startMonth - 1)) / 12) * 12 + (startMonth - 1);
			break;
		default:
			throw new RangeError(`Unknown period preset: "${String(preset)}"`);
	}
	const lastMonth = firstMonth + PRESET_MONTHS[preset] - 1;
	return { from: formatDay(firstDayOf(firstMonth)), to: formatDay(lastDayOf(lastMonth)) };
}

/**
 * The period one or more steps before or after a period of the same preset. The period must be whole calendar months,
 * as periodOf returns it.
 * @param period the period to step from.
 * @param preset the preset whose length a step moves by: a month, a quarter, or a year for the fiscal year and the year.
 * @param steps the number of steps; negative moves back.
 * @returns the stepped period.
 * @throws RangeError when the period is not whole months, or the steps are not an integer.
 */
export function shiftPeriod(period: Period, preset: PeriodPreset, steps: number): Period {
	const from = parseDay(period.from);
	const to = parseDay(period.to);
	if (from.day !== 1 || to.day !== daysInMonth(to.year, to.month)) {
		throw new RangeError(`Period is not whole calendar months: "${period.from}" to "${period.to}"`);
	}
	if (!Number.isInteger(steps)) throw new RangeError(`Steps must be a whole number, not ${steps}`);
	const offset = steps * PRESET_MONTHS[preset];
	return {
		from: formatDay(firstDayOf(monthNumber(from) + offset)),
		to: formatDay(lastDayOf(monthNumber(to) + offset))
	};
}

function clampedToYear(value: CalendarDay, year: number): CalendarDay {
	return { year, month: value.month, day: Math.min(value.day, daysInMonth(year, value.month)) };
}

/**
 * The period a comparison draws against. The previous period of whole calendar months is the same number of months
 * before, so May compares with April and a quarter with the quarter before it. The previous period of any other range has
 * the same number of days and ends the day before the range starts. The same period last year moves both ends back one year, and 29 February becomes 28 February in a year
 * without it.
 * @param period the period being compared.
 * @param kind the comparison.
 * @returns the comparison period, both days inclusive.
 * @throws RangeError when a day does not parse, or the period ends before it starts.
 */
export function comparisonOf(period: Period, kind: ComparisonKind): Period {
	const from = parseDay(period.from);
	const to = parseDay(period.to);
	if (dayNumber(to) < dayNumber(from)) {
		throw new RangeError(`Period ends before it starts: "${period.from}" to "${period.to}"`);
	}
	if (kind === 'previous-period') {
		if (from.day === 1 && to.day === daysInMonth(to.year, to.month)) {
			const months = monthNumber(to) - monthNumber(from) + 1;
			return {
				from: formatDay(firstDayOf(monthNumber(from) - months)),
				to: formatDay(lastDayOf(monthNumber(from) - 1))
			};
		}
		const length = dayNumber(to) - dayNumber(from) + 1;
		const end = dayNumber(from) - 1;
		return { from: formatDay(dayOfNumber(end - length + 1)), to: formatDay(dayOfNumber(end)) };
	}
	if (kind === 'same-period-last-year') {
		return {
			from: formatDay(clampedToYear(from, from.year - 1)),
			to: formatDay(clampedToYear(to, to.year - 1))
		};
	}
	throw new RangeError(`Unknown comparison: "${String(kind)}"`);
}

/**
 * Whether a text is a real YYYY-MM-DD calendar day.
 * @param text the text to check.
 * @returns true for a day that parseDay accepts, false otherwise.
 */
export function isCalendarDay(text: string): boolean {
	try {
		parseDay(text);
		return true;
	} catch {
		return false;
	}
}

/**
 * Whether two periods hold the same first and last day.
 * @param a the first period.
 * @param b the second period.
 * @returns true when both days match.
 */
export function isSamePeriod(a: Period, b: Period): boolean {
	return a.from === b.from && a.to === b.to;
}

/**
 * Whether a period lies inside another, both ends included.
 * @param period the period that must lie inside.
 * @param outer the period that holds it.
 * @returns true when the period starts no earlier and ends no later than the outer period.
 * @throws RangeError when a day does not parse.
 */
export function periodCoveredBy(period: Period, outer: Period): boolean {
	const from = dayNumber(parseDay(period.from));
	const to = dayNumber(parseDay(period.to));
	const outerFrom = dayNumber(parseDay(outer.from));
	const outerTo = dayNumber(parseDay(outer.to));
	return outerFrom <= from && to <= outerTo;
}
