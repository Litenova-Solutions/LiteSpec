import { describe, expect, it } from 'vitest';
import {
	formatTimeText,
	instantOf,
	isTimeOfDay,
	localOf,
	parseTimeText,
	stepTime,
	zoneOffsetText
} from '#blocks/date-time-helpers.js';

// Expected values come from the published rules, not from the code. The European Union changes its clocks on the last
// Sunday of March and October at 01:00 UTC; the United States on the second Sunday of March at 07:00 UTC and the first
// Sunday of November at 06:00 UTC. So in 2026 Amsterdam changes on 2026-03-29 and 2026-10-25, New York on 2026-03-08 and
// 2026-11-01. The wall clock skips 02:00 to 02:59 in the spring and repeats 02:00 to 02:59 in Amsterdam's autumn, and
// 02:00 to 02:59 in New York's spring and 01:00 to 01:59 in its autumn. Times of year with no change use the standard offset.

const AMSTERDAM = 'Europe/Amsterdam';
const NEW_YORK = 'America/New_York';

describe('instantOf', () => {
	it('resolves a wall time that happens once to its instant with the offset of that day (positive)', () => {
		expect(instantOf({ date: '2026-07-01', time: '12:00' }, AMSTERDAM)).toEqual({
			kind: 'ok',
			instant: '2026-07-01T12:00:00+02:00'
		});
		expect(instantOf({ date: '2026-01-15', time: '09:00' }, NEW_YORK)).toEqual({
			kind: 'ok',
			instant: '2026-01-15T09:00:00-05:00'
		});
	});

	it('reads a zone with no offset change at UTC (boundary)', () => {
		expect(instantOf({ date: '2026-06-01', time: '00:00' }, 'UTC')).toEqual({
			kind: 'ok',
			instant: '2026-06-01T00:00:00+00:00'
		});
	});

	it('resolves the last minute before the spring gap and the first minute after it (boundary)', () => {
		expect(instantOf({ date: '2026-03-29', time: '01:59' }, AMSTERDAM)).toEqual({
			kind: 'ok',
			instant: '2026-03-29T01:59:00+01:00'
		});
		expect(instantOf({ date: '2026-03-29', time: '03:00' }, AMSTERDAM)).toEqual({
			kind: 'ok',
			instant: '2026-03-29T03:00:00+02:00'
		});
	});

	it('reports a wall time inside the spring gap as a gap, at its first and last minute (negative and boundary)', () => {
		expect(instantOf({ date: '2026-03-29', time: '02:30' }, AMSTERDAM)).toEqual({ kind: 'gap' });
		expect(instantOf({ date: '2026-03-29', time: '02:00' }, AMSTERDAM)).toEqual({ kind: 'gap' });
		expect(instantOf({ date: '2026-03-29', time: '02:59' }, AMSTERDAM)).toEqual({ kind: 'gap' });
	});

	it('reports a wall time inside the autumn overlap as both instants, earlier first (positive)', () => {
		expect(instantOf({ date: '2026-10-25', time: '02:30' }, AMSTERDAM)).toEqual({
			kind: 'overlap',
			earlier: '2026-10-25T02:30:00+02:00',
			later: '2026-10-25T02:30:00+01:00'
		});
	});

	it('resolves the minutes on either side of the autumn overlap once (boundary)', () => {
		expect(instantOf({ date: '2026-10-25', time: '01:59' }, AMSTERDAM)).toEqual({
			kind: 'ok',
			instant: '2026-10-25T01:59:00+02:00'
		});
		expect(instantOf({ date: '2026-10-25', time: '03:00' }, AMSTERDAM)).toEqual({
			kind: 'ok',
			instant: '2026-10-25T03:00:00+01:00'
		});
	});

	it('resolves New York on its spring and autumn change days (boundary)', () => {
		expect(instantOf({ date: '2026-03-08', time: '01:59' }, NEW_YORK)).toEqual({
			kind: 'ok',
			instant: '2026-03-08T01:59:00-05:00'
		});
		expect(instantOf({ date: '2026-03-08', time: '02:30' }, NEW_YORK)).toEqual({ kind: 'gap' });
		expect(instantOf({ date: '2026-03-08', time: '03:00' }, NEW_YORK)).toEqual({
			kind: 'ok',
			instant: '2026-03-08T03:00:00-04:00'
		});
		expect(instantOf({ date: '2026-11-01', time: '01:30' }, NEW_YORK)).toEqual({
			kind: 'overlap',
			earlier: '2026-11-01T01:30:00-04:00',
			later: '2026-11-01T01:30:00-05:00'
		});
		expect(instantOf({ date: '2026-11-01', time: '02:00' }, NEW_YORK)).toEqual({
			kind: 'ok',
			instant: '2026-11-01T02:00:00-05:00'
		});
	});

	it('throws for a date that does not exist, a time out of range and an unknown zone (negative)', () => {
		expect(() => instantOf({ date: '2026-02-31', time: '09:00' }, AMSTERDAM)).toThrow(RangeError);
		expect(() => instantOf({ date: '2026-07-01', time: '24:00' }, AMSTERDAM)).toThrow(RangeError);
		expect(() => instantOf({ date: '2026-07-01', time: '9:30' }, AMSTERDAM)).toThrow(RangeError);
		expect(() => instantOf({ date: '2026-07-01', time: '09:00' }, 'Mars/Olympus')).toThrow(RangeError);
	});
});

describe('localOf', () => {
	it('reads an instant as the wall time of its zone on each side of the autumn change (positive and boundary)', () => {
		expect(localOf('2026-03-29T01:00:00Z', AMSTERDAM)).toEqual({ date: '2026-03-29', time: '03:00' });
		expect(localOf('2026-03-29T00:59:00Z', AMSTERDAM)).toEqual({ date: '2026-03-29', time: '01:59' });
		expect(localOf('2026-10-25T00:59:00Z', AMSTERDAM)).toEqual({ date: '2026-10-25', time: '02:59' });
		expect(localOf('2026-10-25T01:00:00Z', AMSTERDAM)).toEqual({ date: '2026-10-25', time: '02:00' });
	});

	it('reads an instant with a numeric offset in its own zone (positive)', () => {
		expect(localOf('2026-03-08T07:00:00Z', NEW_YORK)).toEqual({ date: '2026-03-08', time: '03:00' });
		expect(localOf('2026-07-01T12:00:00+02:00', AMSTERDAM)).toEqual({ date: '2026-07-01', time: '12:00' });
	});

	it('gives back the wall time that instantOf resolved, for every time that happens once (invariant)', () => {
		const cases: [{ date: string; time: string }, string][] = [
			[{ date: '2026-07-01', time: '12:00' }, AMSTERDAM],
			[{ date: '2026-03-29', time: '01:59' }, AMSTERDAM],
			[{ date: '2026-10-25', time: '03:00' }, AMSTERDAM],
			[{ date: '2026-03-08', time: '03:00' }, NEW_YORK],
			[{ date: '2026-11-01', time: '02:00' }, NEW_YORK]
		];
		for (const [local, zone] of cases) {
			const resolved = instantOf(local, zone);
			expect(resolved.kind).toBe('ok');
			if (resolved.kind === 'ok') expect(localOf(resolved.instant, zone)).toEqual(local);
		}
	});

	it('throws for text that is not an instant or a zone that does not exist (negative)', () => {
		expect(() => localOf('not an instant', AMSTERDAM)).toThrow(RangeError);
		expect(() => localOf('2026-07-01T12:00:00Z', 'Mars/Olympus')).toThrow(RangeError);
	});
});

describe('zoneOffsetText', () => {
	it('names a zone offset as UTC with a sign and hh:mm, and UTC alone for zero (positive and boundary)', () => {
		expect(zoneOffsetText('2026-07-01T12:00:00+02:00', AMSTERDAM)).toBe('UTC+02:00');
		expect(zoneOffsetText('2026-01-15T09:00:00-05:00', NEW_YORK)).toBe('UTC-05:00');
		expect(zoneOffsetText('2026-01-15T09:00:00Z', 'Europe/London')).toBe('UTC');
		expect(zoneOffsetText('2026-07-01T12:00:00Z', 'Asia/Kolkata')).toBe('UTC+05:30');
	});
});

describe('isTimeOfDay', () => {
	it('accepts two-digit hours and minutes in range (positive and boundary)', () => {
		expect(isTimeOfDay('00:00')).toBe(true);
		expect(isTimeOfDay('23:59')).toBe(true);
	});

	it('refuses a single-digit hour, an hour of 24 and a minute of 60 (negative and boundary)', () => {
		expect(isTimeOfDay('9:30')).toBe(false);
		expect(isTimeOfDay('24:00')).toBe(false);
		expect(isTimeOfDay('12:60')).toBe(false);
	});
});

describe('parseTimeText, 24-hour', () => {
	it('reads H:mm, HH:mm, and three or four digits as H[H]mm (positive)', () => {
		expect(parseTimeText('9:30', false)).toEqual({ ok: true, time: '09:30' });
		expect(parseTimeText('09:30', false)).toEqual({ ok: true, time: '09:30' });
		expect(parseTimeText('930', false)).toEqual({ ok: true, time: '09:30' });
		expect(parseTimeText('0930', false)).toEqual({ ok: true, time: '09:30' });
		expect(parseTimeText('1234', false)).toEqual({ ok: true, time: '12:34' });
	});

	it('trims the text and reads the first and last minute of the day (boundary)', () => {
		expect(parseTimeText('  9:30  ', false)).toEqual({ ok: true, time: '09:30' });
		expect(parseTimeText('0:00', false)).toEqual({ ok: true, time: '00:00' });
		expect(parseTimeText('2359', false)).toEqual({ ok: true, time: '23:59' });
	});

	it('reports empty text as empty (boundary)', () => {
		expect(parseTimeText('', false)).toEqual({ ok: false, code: 'empty' });
		expect(parseTimeText('   ', false)).toEqual({ ok: false, code: 'empty' });
	});

	it('refuses a single minute digit, an hour of 24, a minute of 60 and a 12-hour mark (negative and boundary)', () => {
		expect(parseTimeText('9:5', false)).toEqual({ ok: false, code: 'invalid' });
		expect(parseTimeText('24:00', false)).toEqual({ ok: false, code: 'invalid' });
		expect(parseTimeText('2400', false)).toEqual({ ok: false, code: 'invalid' });
		expect(parseTimeText('12:60', false)).toEqual({ ok: false, code: 'invalid' });
		expect(parseTimeText('9:30 am', false)).toEqual({ ok: false, code: 'invalid' });
		expect(parseTimeText('12345', false)).toEqual({ ok: false, code: 'invalid' });
		expect(parseTimeText('09.30', false)).toEqual({ ok: false, code: 'invalid' });
	});
});

describe('parseTimeText, 12-hour', () => {
	it('reads am and pm, with 12 am as midnight and 12 pm as noon (positive and boundary)', () => {
		expect(parseTimeText('9:30 am', true)).toEqual({ ok: true, time: '09:30' });
		expect(parseTimeText('9 PM', true)).toEqual({ ok: true, time: '21:00' });
		expect(parseTimeText('12:00 am', true)).toEqual({ ok: true, time: '00:00' });
		expect(parseTimeText('12:00 pm', true)).toEqual({ ok: true, time: '12:00' });
		expect(parseTimeText('12:30pm', true)).toEqual({ ok: true, time: '12:30' });
	});

	it('reads the words the consumer supplies, and refuses the default words when others are given (positive and negative)', () => {
		const markers = { am: 'a.m.', pm: 'p.m.' };
		expect(parseTimeText('9:30 a.m.', true, markers)).toEqual({ ok: true, time: '09:30' });
		expect(parseTimeText('9:30 p.m.', true, markers)).toEqual({ ok: true, time: '21:30' });
		expect(parseTimeText('9:30 am', true, markers)).toEqual({ ok: false, code: 'invalid' });
	});

	it('refuses an hour of 0 or 13, a minute of 60, and a time with no am or pm (negative and boundary)', () => {
		expect(parseTimeText('0:30 am', true)).toEqual({ ok: false, code: 'invalid' });
		expect(parseTimeText('13:00 pm', true)).toEqual({ ok: false, code: 'invalid' });
		expect(parseTimeText('9:60 am', true)).toEqual({ ok: false, code: 'invalid' });
		expect(parseTimeText('9:30', true)).toEqual({ ok: false, code: 'invalid' });
	});

	it('throws when a marker is empty, because the time could not be read (negative)', () => {
		expect(() => parseTimeText('9:30 am', true, { am: '', pm: 'pm' })).toThrow(RangeError);
	});
});

describe('formatTimeText', () => {
	it('shows a 24-hour time as it is and a 12-hour time with its word (positive)', () => {
		expect(formatTimeText('09:05', false)).toBe('09:05');
		expect(formatTimeText('00:00', true)).toBe('12:00 am');
		expect(formatTimeText('12:00', true)).toBe('12:00 pm');
		expect(formatTimeText('09:05', true)).toBe('9:05 am');
		expect(formatTimeText('23:59', true)).toBe('11:59 pm');
	});

	it('shows the words the consumer supplies (positive)', () => {
		expect(formatTimeText('09:05', true, { am: 'a.m.', pm: 'p.m.' })).toBe('9:05 a.m.');
	});

	it('throws for text that is not a time of day (negative)', () => {
		expect(() => formatTimeText('9:05', false)).toThrow(RangeError);
	});

	it('reads back every minute of the day in both clocks (invariant)', () => {
		for (let total = 0; total < 1440; total++) {
			const time = `${String(Math.floor(total / 60)).padStart(2, '0')}:${String(total % 60).padStart(2, '0')}`;
			expect(parseTimeText(formatTimeText(time, false), false)).toEqual({ ok: true, time });
			expect(parseTimeText(formatTimeText(time, true), true)).toEqual({ ok: true, time });
		}
	});
});

describe('stepTime', () => {
	it('moves a time by one step and rounds it onto the step grid (positive and boundary)', () => {
		expect(stepTime('09:07', 'up', 15)).toBe('09:15');
		expect(stepTime('09:07', 'down', 15)).toBe('09:00');
		expect(stepTime('09:15', 'up', 15)).toBe('09:30');
		expect(stepTime('09:15', 'down', 15)).toBe('09:00');
		expect(stepTime('09:30', 'up', 60)).toBe('10:00');
	});

	it('wraps the day at midnight in both directions (boundary)', () => {
		expect(stepTime('23:50', 'up', 15)).toBe('00:00');
		expect(stepTime('00:05', 'down', 15)).toBe('00:00');
		expect(stepTime('00:00', 'down', 15)).toBe('23:45');
	});

	it('counts from 00:00 when no time is set (boundary)', () => {
		expect(stepTime('', 'up', 15)).toBe('00:15');
		expect(stepTime('', 'down', 15)).toBe('23:45');
	});

	it('refuses a step that is not a whole number of minutes dividing an hour (negative and boundary)', () => {
		expect(() => stepTime('09:00', 'up', 0)).toThrow(RangeError);
		expect(() => stepTime('09:00', 'up', 7)).toThrow(RangeError);
		expect(() => stepTime('09:00', 'up', 90)).toThrow(RangeError);
		expect(() => stepTime('09:00', 'up', 1.5)).toThrow(RangeError);
	});
});
