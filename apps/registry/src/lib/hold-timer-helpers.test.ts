import { describe, expect, it } from 'vitest';
import {
	holdAnnouncementOf,
	holdClockText,
	holdPhaseOf,
	holdRemainingOf,
	type HoldAnnouncement
} from '#blocks/hold-timer-helpers.js';

const EXPIRY = '2026-12-13T10:01:00Z';
const at = (iso: string) => Date.parse(iso);

describe('holdRemainingOf', () => {
	it('counts the whole seconds from the instant to the expiry', () => {
		expect(holdRemainingOf(EXPIRY, at('2026-12-13T10:00:00Z'))).toBe(60);
		expect(holdRemainingOf(EXPIRY, at('2026-12-13T10:00:30Z'))).toBe(30);
	});

	it('rounds a part second up, so zero shows only at the expiry instant', () => {
		expect(holdRemainingOf(EXPIRY, at('2026-12-13T10:00:59.500Z'))).toBe(1);
		expect(holdRemainingOf(EXPIRY, at('2026-12-13T10:00:59Z'))).toBe(1);
	});

	it('reads zero exactly at the expiry and never below zero after it', () => {
		expect(holdRemainingOf(EXPIRY, at('2026-12-13T10:01:00Z'))).toBe(0);
		expect(holdRemainingOf(EXPIRY, at('2026-12-13T10:05:00Z'))).toBe(0);
	});

	it('reads an ISO instant with an offset as the same instant as its UTC form', () => {
		expect(holdRemainingOf('2026-12-13T11:01:00+01:00', at('2026-12-13T10:00:00Z'))).toBe(60);
	});

	it('throws a RangeError for an expiry that does not parse as an instant', () => {
		expect(() => holdRemainingOf('soon', at('2026-12-13T10:00:00Z'))).toThrow(RangeError);
		expect(() => holdRemainingOf('', at('2026-12-13T10:00:00Z'))).toThrow(RangeError);
	});
});

describe('holdPhaseOf', () => {
	it('reads running above the warn threshold', () => {
		expect(holdPhaseOf(61, 60)).toBe('running');
	});

	it('reads warning at exactly the warn threshold, and by default at sixty seconds', () => {
		expect(holdPhaseOf(60, 60)).toBe('warning');
		expect(holdPhaseOf(60)).toBe('warning');
		expect(holdPhaseOf(61)).toBe('running');
	});

	it('reads expired at zero', () => {
		expect(holdPhaseOf(0, 60)).toBe('expired');
	});

	it('throws a RangeError for negative or part seconds, and for a threshold below one', () => {
		expect(() => holdPhaseOf(-1, 60)).toThrow(RangeError);
		expect(() => holdPhaseOf(1.5, 60)).toThrow(RangeError);
		expect(() => holdPhaseOf(10, 0)).toThrow(RangeError);
	});
});

describe('holdClockText', () => {
	it('draws m:ss with the seconds zero-padded', () => {
		expect(holdClockText(0)).toBe('0:00');
		expect(holdClockText(5)).toBe('0:05');
		expect(holdClockText(600)).toBe('10:00');
	});

	it('draws the last second before an hour as minutes and seconds', () => {
		expect(holdClockText(3599)).toBe('59:59');
	});

	it('draws h:mm:ss from one hour, with the minutes and seconds zero-padded', () => {
		expect(holdClockText(3600)).toBe('1:00:00');
		expect(holdClockText(3723)).toBe('1:02:03');
	});

	it('throws a RangeError for negative or part seconds', () => {
		expect(() => holdClockText(-1)).toThrow(RangeError);
		expect(() => holdClockText(2.5)).toThrow(RangeError);
	});
});

// Each second from the warn threshold down to expiry, collecting the moments a live region speaks.
function sweep(from: number, warnAt: number): [number, HoldAnnouncement][] {
	const spoken: [number, HoldAnnouncement][] = [];
	for (let second = from; second >= 0; second--) {
		const moment = holdAnnouncementOf(second, warnAt);
		if (moment !== null) spoken.push([second, moment]);
	}
	return spoken;
}

describe('holdAnnouncementOf', () => {
	it('speaks at the warn threshold, at thirty and at ten seconds, and at expiry, and nowhere else in a 61 second sweep', () => {
		expect(sweep(61, 60)).toEqual([
			[60, 'warning'],
			[30, 'thirty-seconds'],
			[10, 'ten-seconds'],
			[0, 'expired']
		]);
	});

	it('speaks each moment once when the warn threshold is thirty seconds', () => {
		expect(sweep(40, 30)).toEqual([
			[30, 'warning'],
			[10, 'ten-seconds'],
			[0, 'expired']
		]);
	});

	it('returns null for a second with no moment', () => {
		expect(holdAnnouncementOf(59, 60)).toBeNull();
		expect(holdAnnouncementOf(11, 60)).toBeNull();
	});

	it('throws a RangeError for a negative remaining count or a threshold below one', () => {
		expect(() => holdAnnouncementOf(-1, 60)).toThrow(RangeError);
		expect(() => holdAnnouncementOf(10, 0)).toThrow(RangeError);
	});
});
