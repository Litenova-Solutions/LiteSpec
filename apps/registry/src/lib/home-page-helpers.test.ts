import { describe, expect, it } from 'vitest';
import { homeFigureText, type HomeFigureFormats } from '#blocks/home-page-helpers.js';

// Expected values come from the value-format rules: money shows the currency code and the
// currency's own decimals, a null value has no text, and a date-time shows its wall-clock time
// with the zone stated once.

const formats: HomeFigureFormats = {
	money: 'code-and-the-currency-s-own-decimals',
	moment: 'one-form-per-table-with-the-zone-stated-once'
};

describe('homeFigureText', () => {
	it('positive: a money value shows the code and two decimals for USD', () => {
		expect(homeFigureText('money', { amount: '451.90', currency: 'USD' }, formats)).toBe('USD 451.90');
	});

	it('negative: a figure with no value has no text', () => {
		expect(homeFigureText('quantity', null, formats)).toBeUndefined();
	});

	it('boundary: JPY has no decimals, so the amount is shown whole', () => {
		expect(homeFigureText('money', { amount: '1200', currency: 'JPY' }, formats)).toBe('JPY 1,200');
	});

	it('negative: an amount that is not decimal text is refused', () => {
		expect(() => homeFigureText('money', { amount: '1,20', currency: 'USD' }, formats)).toThrow(RangeError);
	});

	it('positive: a date shows its day, with no time', () => {
		expect(homeFigureText('date', '2026-12-12', formats)).toBe('12 Dec 2026');
	});

	it('positive: a date-time shows the wall-clock time in its own offset', () => {
		expect(homeFigureText('date-time', '2026-12-12T09:00:00+01:00', formats)).toBe('12 Dec 2026, 09:00');
	});
});
