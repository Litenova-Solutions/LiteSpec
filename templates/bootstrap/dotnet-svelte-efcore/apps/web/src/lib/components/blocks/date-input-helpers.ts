import { CalendarDate, toCalendarDate, type DateValue } from '@internationalized/date';

export type TypedValueState = 'empty' | 'valid' | 'invalid';

// CalendarDate clamps an impossible day or month instead of throwing, so a date
// is real only when it survives a round trip through its own fields.
export function strictCalendarDate(
	year: number,
	month: number,
	day: number
): CalendarDate | undefined {
	if (!Number.isInteger(year) || !Number.isInteger(month) || !Number.isInteger(day)) {
		return undefined;
	}
	if (month < 1 || month > 12 || day < 1 || day > 31) {
		return undefined;
	}
	const candidate = new CalendarDate(year, month, day);
	if (candidate.year !== year || candidate.month !== month || candidate.day !== day) {
		return undefined;
	}
	return candidate;
}

// Accepts exactly YYYY-MM-DD with one or two digit month and day.
function parseIsoParts(raw: string): CalendarDate | undefined {
	const parts = /^(\d{4})-(\d{1,2})-(\d{1,2})$/.exec(raw);
	if (!parts) return undefined;
	return strictCalendarDate(Number(parts[1]), Number(parts[2]), Number(parts[3]));
}

export function parseIsoDate(iso: string | undefined): CalendarDate | undefined {
	if (iso === undefined || iso === '') return undefined;
	return parseIsoParts(iso);
}

export function localeIsDayFirst(activeLocale: string | undefined): boolean {
	try {
		const probe = new CalendarDate(2000, 1, 2).toDate('UTC');
		const parts = new Intl.DateTimeFormat(activeLocale, {
			day: 'numeric',
			month: 'numeric',
			year: 'numeric',
			timeZone: 'UTC'
		}).formatToParts(probe);
		const dayIndex = parts.findIndex((part) => part.type === 'day');
		const monthIndex = parts.findIndex((part) => part.type === 'month');
		if (dayIndex === -1 || monthIndex === -1) return true;
		return dayIndex < monthIndex;
	} catch {
		return true;
	}
}

// The record's date format for the locale, such as DD/MM/YYYY or MM/DD/YYYY.
export function dateFormatPattern(activeLocale: string | undefined): string {
	try {
		const parts = new Intl.DateTimeFormat(activeLocale, {
			day: '2-digit',
			month: '2-digit',
			year: 'numeric',
			timeZone: 'UTC'
		}).formatToParts(new Date(Date.UTC(2000, 11, 31)));
		return parts
			.map((part) => {
				if (part.type === 'day') return 'DD';
				if (part.type === 'month') return 'MM';
				if (part.type === 'year') return 'YYYY';
				return part.value.replace(/[^\x20-\x7e]/g, '');
			})
			.join('');
	} catch {
		return 'YYYY-MM-DD';
	}
}

// Accepts an ISO date (YYYY-MM-DD) or a day, month and year joined by ., / or -.
// Slash or dash forms read in the locale order; a first part above 12 can only be a day.
export function parseTypedDate(raw: string, preferDayFirst: boolean): CalendarDate | undefined {
	const trimmed = raw.trim();
	if (trimmed === '') return undefined;
	const iso = parseIsoParts(trimmed);
	if (iso !== undefined || /^\d{4}-/.test(trimmed)) return iso;
	const parts = /^(\d{1,2})[./-](\d{1,2})[./-](\d{4})$/.exec(trimmed);
	if (!parts) return undefined;
	const first = Number(parts[1]);
	const second = Number(parts[2]);
	const year = Number(parts[3]);
	const orders: readonly boolean[] = preferDayFirst ? [true, false] : [false, true];
	for (const isDayFirst of orders) {
		const candidate = strictCalendarDate(
			year,
			isDayFirst ? second : first,
			isDayFirst ? first : second
		);
		if (candidate !== undefined) return candidate;
	}
	return undefined;
}

// Inclusive bounds. An absent bound is open on that side.
export function isWithinBounds(
	date: CalendarDate,
	minDate: CalendarDate | undefined,
	maxDate: CalendarDate | undefined
): boolean {
	if (minDate !== undefined && date.compare(minDate) < 0) return false;
	if (maxDate !== undefined && date.compare(maxDate) > 0) return false;
	return true;
}

// Shows the date in the locale's numeric form when it reads back to the same date, else as ISO.
export function formatTypedDate(
	date: CalendarDate,
	activeLocale: string | undefined,
	preferDayFirst: boolean
): string {
	const iso = date.toString();
	try {
		const formatted = new Intl.DateTimeFormat(activeLocale, {
			day: '2-digit',
			month: '2-digit',
			year: 'numeric',
			timeZone: 'UTC'
		}).format(date.toDate('UTC'));
		const reparsed = parseTypedDate(formatted, preferDayFirst);
		return reparsed !== undefined && reparsed.toString() === iso ? formatted : iso;
	} catch {
		return iso;
	}
}

// A value from outside: empty, a date inside the bounds, or invalid (not a date, or out of bounds).
export function typedValueState(
	value: string,
	preferDayFirst: boolean,
	minDate: CalendarDate | undefined,
	maxDate: CalendarDate | undefined
): TypedValueState {
	if (value === '') return 'empty';
	const selected = parseTypedDate(value, preferDayFirst);
	if (selected === undefined || !isWithinBounds(selected, minDate, maxDate)) return 'invalid';
	return 'valid';
}

// The date the arrow keys reach from a base date, or undefined when there is no base or it leaves the bounds.
export function stepTypedDate(
	base: CalendarDate | undefined,
	days: number,
	minDate: CalendarDate | undefined,
	maxDate: CalendarDate | undefined
): CalendarDate | undefined {
	if (base === undefined) return undefined;
	const stepped = base.add({ days });
	return isWithinBounds(stepped, minDate, maxDate) ? stepped : undefined;
}

// The ISO date of a date the calendar popover selected, or undefined when nothing was selected.
export function calendarSelectionIso(next: DateValue | undefined): string | undefined {
	if (next == null) return undefined;
	return toCalendarDate(next).toString();
}

// Puts a typed range in calendar order. A reversed pair swaps; an empty edge never swaps.
export function orderRange(
	start: string,
	end: string
): { start: string; end: string; swapped: boolean } {
	if (start !== '' && end !== '' && end < start) {
		return { start: end, end: start, swapped: true };
	}
	return { start, end, swapped: false };
}
