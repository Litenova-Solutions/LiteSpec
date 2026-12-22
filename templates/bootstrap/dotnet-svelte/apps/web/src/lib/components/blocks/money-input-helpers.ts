// Pure helpers of the MoneyInput item: the exact decimal text a user types, and the plain amount drawn for editing.
// The decimal and grouping separators come from the locale's own number format; the decimals come from the currency (ISO 4217).

import type { DecimalText } from './table-helpers.js';
import { compareDecimalText } from './table-helpers.js';
import { currencyDigits } from './value-format.js';

/** Why typed text is not an amount: empty, not a number, a sign that is not allowed, or more decimals than the currency carries. */
export type MoneyParseErrorCode = 'empty' | 'invalid' | 'too-many-decimals' | 'negative';

export type MoneyParseResult = { ok: true; amount: DecimalText } | { ok: false; code: MoneyParseErrorCode };

/** Options of parseMoneyText. The locale sets the separators; negatives are refused unless allowed. */
export interface MoneyParseOptions {
	/** Locale of the separators. Defaults to en-GB. */
	locale?: string;
	/** Whether a minus sign is accepted, leading or trailing. Defaults to false. */
	allowNegative?: boolean;
}

/** Options of formatMoneyInputText. */
export interface MoneyEditOptions {
	/** Locale of the decimal separator. Defaults to en-GB. */
	locale?: string;
}

const minusSigns = ['-', '\u2212'];
const spaceGroups = ' \u00a0\u202f';
const exactDecimal = /^(-?)(\d+)(?:\.(\d+))?$/;

function separatorsOf(locale: string): { decimal: string; group: string } {
	const parts = new Intl.NumberFormat(locale).formatToParts(1234567.5);
	return {
		decimal: parts.find((part) => part.type === 'decimal')?.value ?? '.',
		group: parts.find((part) => part.type === 'group')?.value ?? ','
	};
}

/**
 * Parses the amount a user typed into exact decimal text in the currency's own decimals. Nothing is rounded.
 * @param text the typed text. Surrounding spaces are ignored; the locale's grouping separator is accepted only in groups of three digits.
 * @param currency the ISO 4217 code, which sets the most decimals accepted: 2 for USD, 0 for JPY, 3 for KWD.
 * @param options the locale of the separators and whether a minus sign is allowed.
 * @returns the amount as written with no padding, such as "12" for 12, "12.50" for 12,50 in nl-NL, and "1234.50" for 1.234,50 in nl-NL. Otherwise the code of the refusal: empty for blank text, invalid for letters, an exponent, a misplaced or doubled separator, or two signs, negative for a sign when negatives are not allowed (also for -0), and too-many-decimals for more decimals than the currency carries.
 */
export function parseMoneyText(text: string, currency: string, options: MoneyParseOptions = {}): MoneyParseResult {
	const locale = options.locale ?? 'en-GB';
	const allowNegative = options.allowNegative ?? false;
	const body = text.trim();
	if (body === '') return { ok: false, code: 'empty' };

	const leading = minusSigns.includes(body.charAt(0));
	const trailing = minusSigns.includes(body.charAt(body.length - 1));
	if (leading && trailing) return { ok: false, code: 'invalid' };
	const unsigned = body.slice(leading ? 1 : 0, trailing ? -1 : undefined).trim();

	const { decimal, group } = separatorsOf(locale);
	const parts = unsigned.split(decimal);
	if (parts.length > 2) return { ok: false, code: 'invalid' };
	const [integerText = '', fraction] = parts;
	if (fraction !== undefined && !/^\d+$/.test(fraction)) return { ok: false, code: 'invalid' };
	const groupClass = `[${group}${spaceGroups}]`;
	const groupedInteger = new RegExp(`^\\d{1,3}(?:${groupClass}\\d{3})+$`);
	if (!/^\d+$/.test(integerText) && !groupedInteger.test(integerText)) return { ok: false, code: 'invalid' };

	const integer = integerText.replace(/[^\d]/g, '').replace(/^0+(?=\d)/, '');
	const amount = fraction === undefined ? integer : `${integer}.${fraction}`;
	if (leading || trailing) {
		if (!allowNegative) return { ok: false, code: 'negative' };
	}
	if ((fraction?.length ?? 0) > currencyDigits(currency)) return { ok: false, code: 'too-many-decimals' };

	const isZero = /^0*$/.test(integer) && /^0*$/.test(fraction ?? '');
	return { ok: true, amount: (leading || trailing) && !isZero ? `-${amount}` : amount };
}

/**
 * Draws an amount for editing: no currency code and no grouping, the locale's decimal separator, and the decimals the value has.
 * @param amount exact decimal text such as "12.50" or "-0.5".
 * @param currency the ISO 4217 code of the amount.
 * @param options the locale of the decimal separator.
 * @returns the plain amount, such as "12,50" in nl-NL and "1234.50" in en-GB. Throws a RangeError for text that is not decimal text or that has more decimals than the currency carries.
 */
export function formatMoneyInputText(amount: DecimalText, currency: string, options: MoneyEditOptions = {}): string {
	const match = exactDecimal.exec(amount);
	if (match === null) throw new RangeError(`amount is not decimal text: ${amount}`);
	const [, sign = '', whole = '0', fraction] = match;
	if (fraction !== undefined && fraction.length > currencyDigits(currency)) {
		throw new RangeError(`amount ${amount} has more decimals than ${currency} carries (${currencyDigits(currency)})`);
	}
	const { decimal } = separatorsOf(options.locale ?? 'en-GB');
	return `${sign}${whole}${fraction === undefined ? '' : `${decimal}${fraction}`}`;
}

/**
 * Whether two amounts hold the same value.
 * @param a exact decimal text.
 * @param b exact decimal text.
 * @returns true when they are equal by value, so "12.50" and "12.5" are the same. Throws a RangeError when either is not exact decimal text.
 */
export function isSameMoneyText(a: DecimalText, b: DecimalText): boolean {
	return compareDecimalText(a, b) === 0;
}
