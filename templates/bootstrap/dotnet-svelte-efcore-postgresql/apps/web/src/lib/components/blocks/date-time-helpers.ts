// Pure helpers of the DateTimeInput and TimeInput items: a wall time in an IANA zone resolved to an
// instant, the reverse, and the text of a time of day. Only Intl is used; no date package.
// A wall time is a LocalDateTime; an instant is an ISO 8601 text with a numeric offset, such as 2026-07-01T12:00:00+02:00.

/** A wall-clock date and time with no zone: the date as YYYY-MM-DD and the time as 24-hour HH:mm. */
export interface LocalDateTime {
	date: string;
	time: string;
}

/**
 * How a wall time resolves in a zone. A gap is a wall time the clocks skip on the spring-forward day, so it has no instant.
 * An overlap is a wall time that happens twice on the fall-back day; the caller picks the earlier or the later instant.
 */
export type InstantResolution =
	| { kind: 'ok'; instant: string }
	| { kind: 'gap' }
	| { kind: 'overlap'; earlier: string; later: string };

/** The words a 12-hour time is read and written with. The consumer supplies them localized. */
export interface TimeMarkers {
	am: string;
	pm: string;
}

/** Why a typed time did not parse: empty text, or text that is not a time. */
export type TimeParseResult = { ok: true; time: string } | { ok: false; code: 'empty' | 'invalid' };

/** The step of a time, in minutes, that divides an hour evenly: 1 to 60. */
export type MinuteStep = number;

const MINUTE_MS = 60_000;
const DAY_MS = 86_400_000;
const DAY_MINUTES = 1440;

const formatters = new Map<string, Intl.DateTimeFormat>();

function formatterOf(zone: string): Intl.DateTimeFormat {
	let formatter = formatters.get(zone);
	if (formatter === undefined) {
		formatter = new Intl.DateTimeFormat('en-GB', {
			timeZone: zone,
			hourCycle: 'h23',
			year: 'numeric',
			month: 'numeric',
			day: 'numeric',
			hour: 'numeric',
			minute: 'numeric',
			second: 'numeric'
		});
		formatters.set(zone, formatter);
	}
	return formatter;
}

/**
 * The offset of a zone at an instant, in whole minutes east of UTC.
 * @param instant the instant in milliseconds since the epoch.
 * @param zone an IANA zone name such as Europe/Amsterdam. An unknown zone throws a RangeError.
 * @returns the offset, such as 60 for UTC+01:00 and -300 for UTC-05:00.
 */
function zoneOffsetMinutes(instant: number, zone: string): number {
	const parts = formatterOf(zone).formatToParts(new Date(instant));
	const field = (type: Intl.DateTimeFormatPartTypes): number =>
		Number(parts.find((part) => part.type === type)?.value);
	const wall = Date.UTC(field('year'), field('month') - 1, field('day'), field('hour'), field('minute'), field('second'));
	return Math.round((wall - Math.floor(instant / 1000) * 1000) / MINUTE_MS);
}

/**
 * Parses a calendar date and a 24-hour time into the wall clock as if it were UTC.
 * @param local the date as YYYY-MM-DD and the time as HH:mm. Anything else throws a RangeError.
 * @returns milliseconds of the wall clock read as UTC.
 */
function wallMillisOf(local: LocalDateTime): number {
	const date = /^(\d{4})-(\d{2})-(\d{2})$/.exec(local.date);
	if (date === null || !isTimeOfDay(local.time)) {
		throw new RangeError(`not a local date and time: ${local.date} ${local.time}`);
	}
	const year = Number(date[1]);
	const month = Number(date[2]);
	const day = Number(date[3]);
	const wall = new Date(Date.UTC(year, month - 1, day, Number(local.time.slice(0, 2)), Number(local.time.slice(3, 5))));
	if (wall.getUTCFullYear() !== year || wall.getUTCMonth() !== month - 1 || wall.getUTCDate() !== day) {
		throw new RangeError(`not a calendar date: ${local.date}`);
	}
	return wall.getTime();
}

/**
 * The text of an instant with its offset, such as 2026-07-01T12:00:00+02:00.
 * @param instant the instant in milliseconds since the epoch.
 * @param offset the zone offset at that instant, in minutes east of UTC.
 * @returns the wall time at that offset, to the second, with the offset as +hh:mm or -hh:mm.
 */
function instantText(instant: number, offset: number): string {
	const wall = new Date(instant + offset * MINUTE_MS).toISOString().slice(0, 19);
	const abs = Math.abs(offset);
	const sign = offset < 0 ? '-' : '+';
	return `${wall}${sign}${pad2(Math.floor(abs / 60))}:${pad2(abs % 60)}`;
}

function pad2(value: number): string {
	return String(value).padStart(2, '0');
}

/**
 * Resolves a wall time in a zone to an instant. A wall time the clocks skip is a gap; one that happens twice is an overlap.
 * @param local the wall time, the date as YYYY-MM-DD and the time as 24-hour HH:mm.
 * @param zone an IANA zone name. An unknown zone throws a RangeError, and a malformed wall time throws a RangeError.
 * @returns the instant when the wall time happens once, a gap when it does not happen, or both instants when it happens twice, earlier first.
 */
export function instantOf(local: LocalDateTime, zone: string): InstantResolution {
	const wall = wallMillisOf(local);
	// The offsets on either side of the day: a wall time is read at one of them.
	const offsets = new Set([zoneOffsetMinutes(wall - DAY_MS, zone), zoneOffsetMinutes(wall + DAY_MS, zone)]);
	const instants: number[] = [];
	for (const offset of offsets) {
		const candidate = wall - offset * MINUTE_MS;
		if (zoneOffsetMinutes(candidate, zone) === offset) instants.push(candidate);
	}
	instants.sort((a, b) => a - b);
	const first = instants[0];
	const second = instants[1];
	if (first === undefined) return { kind: 'gap' };
	const firstOffset = zoneOffsetMinutes(first, zone);
	if (second === undefined) return { kind: 'ok', instant: instantText(first, firstOffset) };
	return {
		kind: 'overlap',
		earlier: instantText(first, firstOffset),
		later: instantText(second, zoneOffsetMinutes(second, zone))
	};
}

/**
 * The wall time of an instant in a zone.
 * @param instant an ISO 8601 instant with an offset or Z, such as 2026-07-01T12:00:00+02:00.
 * @param zone an IANA zone name. An unknown zone or a text that is not an instant throws a RangeError.
 * @returns the date as YYYY-MM-DD and the time as HH:mm in that zone.
 */
export function localOf(instant: string, zone: string): LocalDateTime {
	const time = Date.parse(instant);
	if (Number.isNaN(time)) throw new RangeError(`not an ISO 8601 instant: ${instant}`);
	const wall = new Date(time + zoneOffsetMinutes(time, zone) * MINUTE_MS).toISOString();
	return { date: wall.slice(0, 10), time: wall.slice(11, 16) };
}

/**
 * The text of a zone's offset at an instant, the way the other items name a zone.
 * @param instant an ISO 8601 instant with an offset or Z.
 * @param zone an IANA zone name.
 * @returns UTC for a zero offset, otherwise UTC, a sign and hh:mm, such as UTC+02:00 or UTC-05:00.
 */
export function zoneOffsetText(instant: string, zone: string): string {
	const offset = zoneOffsetMinutes(Date.parse(instant), zone);
	if (offset === 0) return 'UTC';
	const abs = Math.abs(offset);
	return `UTC${offset < 0 ? '-' : '+'}${pad2(Math.floor(abs / 60))}:${pad2(abs % 60)}`;
}

/**
 * Whether text is a 24-hour time of day written HH:mm.
 * @param time the text to check.
 * @returns true for 00:00 to 23:59 with two digits each, false for anything else.
 */
export function isTimeOfDay(time: string): boolean {
	return /^([01]\d|2[0-3]):[0-5]\d$/.test(time);
}

function escapeRegExp(text: string): string {
	return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

function timeOfMinutes(total: number): string {
	return `${pad2(Math.floor(total / 60))}:${pad2(total % 60)}`;
}

/**
 * Reads a typed time. A 24-hour time is H:mm or HH:mm, or three or four digits read as H[H]mm (930 and 0930 are 09:30).
 * A 12-hour time is H or HH, an optional :mm, and the am or pm word, and needs that word.
 * @param text the typed text. It is trimmed; empty text returns the code empty.
 * @param hour12 true to read a 12-hour time.
 * @param markers the am and pm words of the locale. Each must not be empty; otherwise a RangeError is thrown.
 * @returns the time as HH:mm, or the code invalid for anything else.
 */
export function parseTimeText(text: string, hour12: boolean, markers: TimeMarkers = { am: 'am', pm: 'pm' }): TimeParseResult {
	const typed = text.trim();
	if (typed === '') return { ok: false, code: 'empty' };
	const invalid = { ok: false, code: 'invalid' } as const;
	if (hour12) {
		if (markers.am.trim() === '' || markers.pm.trim() === '') throw new RangeError('the am and pm words must not be empty');
		const match = new RegExp(`^(\\d{1,2})(?::(\\d{2}))?\\s*(${escapeRegExp(markers.am)}|${escapeRegExp(markers.pm)})$`, 'i').exec(typed);
		if (match === null) return invalid;
		const hour = Number(match[1]);
		const minute = Number(match[2] ?? '0');
		if (hour < 1 || hour > 12 || minute > 59) return invalid;
		const isAm = (match[3] ?? '').toLowerCase() === markers.am.toLowerCase();
		const hour24 = (hour % 12) + (isAm ? 0 : 12);
		return { ok: true, time: timeOfMinutes(hour24 * 60 + minute) };
	}
	const colon = /^(\d{1,2}):(\d{2})$/.exec(typed);
	const digits = /^(\d{3,4})$/.exec(typed);
	let hour: number;
	let minute: number;
	if (colon !== null) {
		hour = Number(colon[1]);
		minute = Number(colon[2]);
	} else if (digits !== null) {
		const value = digits[1] ?? '';
		hour = Number(value.slice(0, -2));
		minute = Number(value.slice(-2));
	} else {
		return invalid;
	}
	if (hour > 23 || minute > 59) return invalid;
	return { ok: true, time: timeOfMinutes(hour * 60 + minute) };
}

/**
 * The text of a time of day for the field. A 24-hour time is shown as HH:mm; a 12-hour time as H:mm and the am or pm word.
 * @param time the time as HH:mm. Anything else throws a RangeError.
 * @param hour12 true to show a 12-hour time.
 * @param markers the am and pm words of the locale.
 * @returns the text shown, such as 09:30, or 9:30 am.
 */
export function formatTimeText(time: string, hour12: boolean, markers: TimeMarkers = { am: 'am', pm: 'pm' }): string {
	if (!isTimeOfDay(time)) throw new RangeError(`not a time of day: ${time}`);
	if (!hour12) return time;
	const hour = Number(time.slice(0, 2));
	const minute = time.slice(3, 5);
	const hour12Value = hour % 12 === 0 ? 12 : hour % 12;
	return `${hour12Value}:${minute} ${hour < 12 ? markers.am : markers.pm}`;
}

/**
 * Moves a time by one step and rounds it onto the step grid, so 09:07 up by 15 minutes is 09:15 and down is 09:00.
 * The day wraps at midnight. An empty time counts from 00:00.
 * @param time the time as HH:mm, or '' for none.
 * @param direction up or down.
 * @param step the step in minutes: a whole number from 1 to 60 that divides 60. Any other step throws a RangeError.
 * @returns the new time as HH:mm.
 */
export function stepTime(time: string, direction: 'up' | 'down', step: MinuteStep): string {
	if (!Number.isInteger(step) || step < 1 || step > 60 || 60 % step !== 0) {
		throw new RangeError(`step must be a whole number of minutes that divides 60: ${step}`);
	}
	const total = time === '' ? 0 : Number(time.slice(0, 2)) * 60 + Number(time.slice(3, 5));
	const next = direction === 'up' ? (Math.floor(total / step) + 1) * step : (Math.ceil(total / step) - 1) * step;
	return timeOfMinutes(((next % DAY_MINUTES) + DAY_MINUTES) % DAY_MINUTES);
}
