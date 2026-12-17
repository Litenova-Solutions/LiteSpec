import { describe, expect, it } from 'vitest';
import {
	cellTextOf,
	currencyDigits,
	formatDay,
	formatMoney,
	formatMoment,
	momentZone,
	moneyToneOf,
	sharedCurrencyOf,
	tableZoneOf
} from '#blocks/value-format.js';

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
		expect(formatMoney('1200', 'JPY', own)).toBe('JPY 1,200');
		expect(formatMoney('1.234', 'KWD', own)).toBe('KWD 1.234');
		expect(formatMoney('1.2', 'KWD', own)).toBe('KWD 1.200');
	});

	it('groups thousands by default and leaves amounts under a thousand unchanged', () => {
		expect(formatMoney('1250.00', 'EUR', own)).toBe('EUR 1,250.00');
		expect(formatMoney('4625.00', 'EUR', own)).toBe('EUR 4,625.00');
		expect(formatMoney('42.5', 'EUR', own)).toBe('EUR 42.50');
		expect(formatMoney('999', 'USD', own)).toBe('USD 999.00');
		expect(formatMoney('1000', 'USD', own)).toBe('USD 1,000.00');
		expect(formatMoney('-4625', 'USD', 'money-out-in-red-with-a-true-minus')).toBe('USD \u22124,625.00');
	});

	it('groups thousands in the separators of the given locale', () => {
		expect(formatMoney('4625.00', 'EUR', own, 'nl-NL')).toBe('EUR 4.625,00');
		expect(formatMoney('1250.00', 'EUR', own, 'nl-NL')).toBe('EUR 1.250,00');
		expect(formatMoney('1200', 'JPY', own, 'nl-NL')).toBe('JPY 1.200');
		expect(formatMoney('42.5', 'EUR', own, 'en-IE')).toBe('EUR 42.50');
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
		expect(formatMoney('12345678901234567890.12', 'USD', own)).toBe('USD 12,345,678,901,234,567,890.12');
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

describe('moneyToneOf', () => {
	const red = 'money-out-in-red-with-a-true-minus';

	it('draws a negative amount in the destructive tone under the red pattern', () => {
		expect(moneyToneOf('-0.50', red)).toBe('negative');
		expect(moneyToneOf('-10', red)).toBe('negative');
	});

	it('keeps a positive amount, a zero and a pattern without red neutral', () => {
		expect(moneyToneOf('12.50', red)).toBe('neutral');
		expect(moneyToneOf('-0.00', red)).toBe('neutral');
		expect(moneyToneOf('0', red)).toBe('neutral');
		expect(moneyToneOf('-0.50', 'code-and-the-currency-s-own-decimals')).toBe('neutral');
	});
});

describe('cellTextOf', () => {
	const formats = { money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' } as const;

	it('writes money, a moment, a calendar date and other values as the cell text', () => {
		expect(cellTextOf('money', { amount: '12.5', currency: 'USD' }, formats)).toBe('USD 12.50');
		expect(cellTextOf('money', { amount: '4625.00', currency: 'EUR' }, formats)).toBe('EUR 4,625.00');
		expect(cellTextOf('date-time', '2026-12-12T09:00:00+01:00', formats)).toBe('12 Dec 2026, 09:00');
		expect(cellTextOf('date', '2026-12-12', formats)).toBe('12 Dec 2026');
		expect(cellTextOf('quantity', '-3.5', formats)).toBe('-3.5');
	});

	it('writes no text for a missing value', () => {
		expect(cellTextOf('text', null, formats)).toBe('');
		expect(cellTextOf('text', undefined, formats)).toBe('');
	});
});

describe('sharedCurrencyOf', () => {
	it('returns the currency every money value shares', () => {
		expect(sharedCurrencyOf([{ amount: '1.00', currency: 'USD' }, null, { amount: '2.00', currency: 'USD' }])).toBe('USD');
	});

	it('returns null when the currencies differ, or when no money value exists', () => {
		expect(sharedCurrencyOf([{ amount: '1.00', currency: 'USD' }, { amount: '2.00', currency: 'EUR' }])).toBeNull();
		expect(sharedCurrencyOf([])).toBeNull();
		expect(sharedCurrencyOf([null, 'text'])).toBeNull();
	});
});

describe('tableZoneOf', () => {
	const rows = [
		{ reimbursedAt: '2026-12-12T09:00:00+01:00' },
		{ reimbursedAt: '2026-12-13T10:30:00+01:00' }
	];

	it('states the zone once when the pattern asks for it and every instant shares one offset', () => {
		expect(tableZoneOf(rows, ['reimbursedAt'], 'one-form-per-table-with-the-zone-stated-once')).toBe('UTC+01:00');
	});

	it('states no zone under the other moment patterns, with no rows, or when the offsets differ', () => {
		expect(tableZoneOf(rows, ['reimbursedAt'], 'a-time-with-the-zone-on-every-value')).toBeNull();
		expect(tableZoneOf([], ['reimbursedAt'], 'one-form-per-table-with-the-zone-stated-once')).toBeNull();
		expect(
			tableZoneOf(
				[{ reimbursedAt: '2026-12-12T09:00:00+01:00' }, { reimbursedAt: '2026-12-12T09:00:00Z' }],
				['reimbursedAt'],
				'one-form-per-table-with-the-zone-stated-once'
			)
		).toBeNull();
	});
});
