import { describe, expect, it } from 'vitest';
import {
	formatMoneyInputText,
	isSameMoneyText,
	parseMoneyText
} from '#blocks/money-input-helpers.js';

// Expected values come from the contract: the separators of the locale (en-GB: point and comma; nl-NL: comma and point),
// and the ISO 4217 minor units (USD 2, JPY 0, KWD 3). Nothing is rounded, and no amount is padded.

describe('parseMoneyText', () => {
	it('reads a whole amount and an amount with the currency decimals (positive)', () => {
		expect(parseMoneyText('12', 'USD')).toEqual({ ok: true, amount: '12' });
		expect(parseMoneyText('12.34', 'USD')).toEqual({ ok: true, amount: '12.34' });
	});

	it('reads the locale separators, a pasted Dutch amount and an English one (positive)', () => {
		expect(parseMoneyText('12,50', 'EUR', { locale: 'nl-NL' })).toEqual({ ok: true, amount: '12.50' });
		expect(parseMoneyText('1.234,50', 'EUR', { locale: 'nl-NL' })).toEqual({ ok: true, amount: '1234.50' });
		expect(parseMoneyText('1,234.50', 'USD', { locale: 'en-GB' })).toEqual({ ok: true, amount: '1234.50' });
	});

	it('keeps the decimals the user typed without padding them (positive)', () => {
		expect(parseMoneyText('12.5', 'USD')).toEqual({ ok: true, amount: '12.5' });
		expect(parseMoneyText('12.50', 'USD')).toEqual({ ok: true, amount: '12.50' });
	});

	it('accepts a zero-decimal currency and a three-decimal currency at their own digits (boundary)', () => {
		expect(parseMoneyText('1200', 'JPY')).toEqual({ ok: true, amount: '1200' });
		expect(parseMoneyText('1.234', 'KWD')).toEqual({ ok: true, amount: '1.234' });
	});

	it('refuses a decimal in a zero-decimal currency and a fourth decimal (boundary)', () => {
		expect(parseMoneyText('12.5', 'JPY')).toEqual({ ok: false, code: 'too-many-decimals' });
		expect(parseMoneyText('1.2345', 'KWD')).toEqual({ ok: false, code: 'too-many-decimals' });
	});

	it('refuses a third decimal in a two-decimal currency (boundary)', () => {
		expect(parseMoneyText('12.345', 'USD')).toEqual({ ok: false, code: 'too-many-decimals' });
	});

	it('refuses empty and blank text (negative)', () => {
		expect(parseMoneyText('', 'USD')).toEqual({ ok: false, code: 'empty' });
		expect(parseMoneyText('   ', 'USD')).toEqual({ ok: false, code: 'empty' });
	});

	it('refuses letters, an exponent, a trailing separator, a missing whole part and a plus sign (negative)', () => {
		expect(parseMoneyText('abc', 'USD')).toEqual({ ok: false, code: 'invalid' });
		expect(parseMoneyText('1e3', 'USD')).toEqual({ ok: false, code: 'invalid' });
		expect(parseMoneyText('12.', 'USD')).toEqual({ ok: false, code: 'invalid' });
		expect(parseMoneyText('.5', 'USD')).toEqual({ ok: false, code: 'invalid' });
		expect(parseMoneyText('+5', 'USD')).toEqual({ ok: false, code: 'invalid' });
	});

	it('refuses two separators in a row, a group of the wrong size and a comma as decimal in en-GB (negative)', () => {
		expect(parseMoneyText('12,,5', 'USD')).toEqual({ ok: false, code: 'invalid' });
		expect(parseMoneyText('1..5', 'USD', { locale: 'nl-NL' })).toEqual({ ok: false, code: 'invalid' });
		expect(parseMoneyText('1,23', 'USD', { locale: 'en-GB' })).toEqual({ ok: false, code: 'invalid' });
		expect(parseMoneyText('12,50', 'USD', { locale: 'en-GB' })).toEqual({ ok: false, code: 'invalid' });
	});

	it('refuses a minus sign when negatives are not allowed, leading or trailing (negative)', () => {
		expect(parseMoneyText('-12', 'USD')).toEqual({ ok: false, code: 'negative' });
		expect(parseMoneyText('12-', 'USD')).toEqual({ ok: false, code: 'negative' });
	});

	it('reads a leading and a trailing minus when negatives are allowed (positive)', () => {
		expect(parseMoneyText('-12.50', 'USD', { allowNegative: true })).toEqual({ ok: true, amount: '-12.50' });
		expect(parseMoneyText('12.50-', 'USD', { allowNegative: true })).toEqual({ ok: true, amount: '-12.50' });
	});

	it('refuses two minus signs even when negatives are allowed (negative)', () => {
		expect(parseMoneyText('-1-', 'USD', { allowNegative: true })).toEqual({ ok: false, code: 'invalid' });
		expect(parseMoneyText('--5', 'USD', { allowNegative: true })).toEqual({ ok: false, code: 'invalid' });
	});

	it('draws zero with a minus as zero when negatives are allowed, and refuses it when they are not (boundary)', () => {
		expect(parseMoneyText('-0', 'USD', { allowNegative: true })).toEqual({ ok: true, amount: '0' });
		expect(parseMoneyText('-0', 'USD')).toEqual({ ok: false, code: 'negative' });
		expect(parseMoneyText('0', 'USD')).toEqual({ ok: true, amount: '0' });
		expect(parseMoneyText('0.00', 'USD')).toEqual({ ok: true, amount: '0.00' });
	});

	it('keeps a 30-digit amount exact as text (boundary)', () => {
		const digits = '123456789012345678901234567890';
		expect(parseMoneyText(digits, 'USD')).toEqual({ ok: true, amount: digits });
		expect(parseMoneyText(`${digits}.99`, 'USD')).toEqual({ ok: true, amount: `${digits}.99` });
	});

	it('ignores spaces around the amount (boundary)', () => {
		expect(parseMoneyText('  12.5  ', 'USD')).toEqual({ ok: true, amount: '12.5' });
	});
});

describe('formatMoneyInputText', () => {
	it('draws the locale decimal separator and the decimals the value has (positive)', () => {
		expect(formatMoneyInputText('12.50', 'USD', { locale: 'nl-NL' })).toBe('12,50');
		expect(formatMoneyInputText('12.50', 'USD')).toBe('12.50');
	});

	it('draws no grouping while editing (boundary)', () => {
		expect(formatMoneyInputText('1234.50', 'USD')).toBe('1234.50');
	});

	it('draws a zero-decimal amount without a point (boundary)', () => {
		expect(formatMoneyInputText('1200', 'JPY')).toBe('1200');
	});

	it('draws a negative amount with its sign (positive)', () => {
		expect(formatMoneyInputText('-0.5', 'USD')).toBe('-0.5');
	});

	it('refuses text with more decimals than the currency carries (negative)', () => {
		expect(() => formatMoneyInputText('12.345', 'USD')).toThrow(RangeError);
		expect(() => formatMoneyInputText('12.5', 'JPY')).toThrow(RangeError);
	});

	it('refuses text that is not exact decimal text (negative)', () => {
		expect(() => formatMoneyInputText('1e3', 'USD')).toThrow(RangeError);
	});
});

describe('isSameMoneyText', () => {
	it('compares by value, so trailing zeros do not matter (positive)', () => {
		expect(isSameMoneyText('12.50', '12.5')).toBe(true);
	});

	it('finds a different amount different (negative)', () => {
		expect(isSameMoneyText('12.50', '12.51')).toBe(false);
	});

	it('finds the smallest step different (boundary)', () => {
		expect(isSameMoneyText('0.01', '0.00')).toBe(false);
		expect(isSameMoneyText('-0', '0')).toBe(true);
	});
});
