import { describe, expect, it } from 'vitest';
import { currencyDigits, formatDay, formatMoney, formatMoment, momentZone } from '#blocks/value-format.js';

// Expected values come from ISO 4217 (USD 2 decimals, JPY 0, KWD 3) and from the
// option names of the Writing an Amount and Writing a Moment records.

describe('currencyDigits', () => {
	it('reads the currency own decimals', () => {
		expect(currencyDigits('USD')).toBe(2);
		expect(currencyDigits('JPY')).toBe(0);
		expect(currencyDigits('KWD')).toBe(3);
	});
});

describe('formatMoney', () => {
	const own = 'code-and-the-currency-s-own-decimals';

	it('writes the code and the currency own decimals', () => {
		expect(formatMoney('12.5', 'USD', own)).toBe('USD 12.50');
		expect(formatMoney('1200', 'JPY', own)).toBe('JPY 1200');
		expect(formatMoney('1.234', 'KWD', own)).toBe('KWD 1.234');
		expect(formatMoney('1.2', 'KWD', own)).toBe('KWD 1.200');
	});

	it('writes a negative amount with a hyphen, or a true minus in the red pattern', () => {
		expect(formatMoney('-0.5', 'USD', own)).toBe('USD -0.50');
		expect(formatMoney('-0.5', 'USD', 'money-out-in-red-with-a-true-minus')).toBe('USD \u22120.50');
	});

	it('keeps the total-row pattern on the currency decimals for each cell', () => {
		expect(formatMoney('3', 'USD', 'code-and-decimals-with-the-column-totals-at-the-foot')).toBe('USD 3.00');
	});

	it('handles the boundaries: zero, a minus with no whole part, and a long amount', () => {
		expect(formatMoney('0', 'USD', own)).toBe('USD 0.00');
		expect(formatMoney('-0.5', 'USD', own)).toBe('USD -0.50');
		expect(formatMoney('12345678901234567890.12', 'USD', own)).toBe('USD 12345678901234567890.12');
	});

	it('refuses text that is not decimal text', () => {
		for (const amount of ['1,000', '+1', '1e3', '', 'twelve', '1.2.3']) {
			expect(() => formatMoney(amount, 'USD', own), amount).toThrow(RangeError);
		}
	});

	it('refuses more decimals than the currency carries', () => {
		expect(() => formatMoney('1.005', 'USD', own)).toThrow(RangeError);
		expect(() => formatMoney('1.5', 'JPY', own)).toThrow(RangeError);
	});
});

describe('formatMoment', () => {
	it('writes the date and time in the instant own offset, without the zone', () => {
		expect(formatMoment('2026-12-12T09:00:00+01:00', 'one-form-per-table-with-the-zone-stated-once')).toBe('12 Dec 2026, 09:00');
	});

	it('writes the time alone in the grouped pattern', () => {
		expect(formatMoment('2026-12-12T09:05:00+01:00', 'grouped-by-day-so-the-column-is-the-day')).toBe('09:05');
	});

	it('writes the zone on every value in the last pattern', () => {
		expect(formatMoment('2026-12-12T09:00:00+01:00', 'a-time-with-the-zone-on-every-value')).toBe('12 Dec 2026, 09:00 UTC+01:00');
		expect(formatMoment('2026-12-12T09:00:00Z', 'a-time-with-the-zone-on-every-value')).toBe('12 Dec 2026, 09:00 UTC');
	});

	it('keeps the wall clock of a late evening west of UTC and of a just-past-midnight instant east of it', () => {
		expect(formatMoment('2026-12-12T23:59:00-05:00', 'one-form-per-table-with-the-zone-stated-once')).toBe('12 Dec 2026, 23:59');
		expect(formatMoment('2026-12-12T00:30:00+01:00', 'one-form-per-table-with-the-zone-stated-once')).toBe('12 Dec 2026, 00:30');
	});

	it('refuses text with no offset and text that is not an instant', () => {
		expect(() => formatMoment('2026-12-12T09:00:00', 'one-form-per-table-with-the-zone-stated-once')).toThrow(RangeError);
		expect(() => formatMoment('not a moment', 'one-form-per-table-with-the-zone-stated-once')).toThrow(RangeError);
	});
});

describe('momentZone', () => {
	it('states the zone once when every value shares one offset', () => {
		expect(momentZone(['2026-12-12T09:00:00+01:00', '2026-12-13T10:00:00+01:00'])).toBe('UTC+01:00');
		expect(momentZone(['2026-12-12T09:00:00Z'])).toBe('UTC');
	});

	it('states no zone when the offsets differ or there are no values', () => {
		expect(momentZone(['2026-12-12T09:00:00+01:00', '2026-12-12T09:00:00Z'])).toBeNull();
		expect(momentZone([])).toBeNull();
	});
});

describe('formatDay', () => {
	it('writes a calendar date with no time', () => {
		expect(formatDay('2026-12-12')).toBe('12 Dec 2026');
	});

	it('refuses text that is not a calendar date', () => {
		expect(() => formatDay('12/12/2026')).toThrow(RangeError);
		expect(() => formatDay('2026-13-01')).toThrow(RangeError);
	});
});
