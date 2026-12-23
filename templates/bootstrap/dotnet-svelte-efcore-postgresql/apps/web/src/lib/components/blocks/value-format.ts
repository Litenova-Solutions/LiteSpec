import type { DataTableColumnKind } from './table-helpers.js';

// Formats for money and moments in a table cell. Money stays exact: an amount
// is decimal text, never a JavaScript number, so no digit is rounded away.
// The patterns are the options of the Writing an Amount and Writing a Moment
// records (schemas/record.schema.yaml, the entry point's money and moment).

// Exact money: the amount is decimal text and the currency an ISO 4217 code.
export interface Money {
	amount: string;
	currency: string;
}

// A value a page template draws: text for ids, text, quantities, dates and statuses;
// a boolean for a status that is yes or no; exact money; null for no value.
export type TemplateValue = string | boolean | Money | null;

export type MoneyPattern =
	| 'code-and-the-currency-s-own-decimals'
	| 'code-and-decimals-with-the-column-totals-at-the-foot'
	| 'money-out-in-red-with-a-true-minus';

export type MomentPattern =
	| 'one-form-per-table-with-the-zone-stated-once'
	| 'grouped-by-day-so-the-column-is-the-day'
	| 'a-time-with-the-zone-on-every-value';

export const moneyPatterns: readonly MoneyPattern[] = [
	'code-and-the-currency-s-own-decimals',
	'code-and-decimals-with-the-column-totals-at-the-foot',
	'money-out-in-red-with-a-true-minus'
];

export const momentPatterns: readonly MomentPattern[] = [
	'one-form-per-table-with-the-zone-stated-once',
	'grouped-by-day-so-the-column-is-the-day',
	'a-time-with-the-zone-on-every-value'
];

// An optional minus sign, whole digits, and an optional fraction. Nothing else:
// no plus sign, no grouping separator and no exponent.
const decimalText = /^(-?)(\d+)(?:\.(\d+))?$/;

const trueMinus = '\u2212';

/**
 * The number of decimal digits a currency carries, from the runtime's ISO 4217 table.
 * @param currency an ISO 4217 code such as USD, JPY or KWD.
 * @returns the currency's own digits: 2 for USD, 0 for JPY, 3 for KWD.
 */
export function currencyDigits(currency: string): number {
	return new Intl.NumberFormat('en', { style: 'currency', currency }).resolvedOptions().maximumFractionDigits ?? 2;
}

// The grouping and decimal separators of one locale, read from its own number
// format around a sample value. A locale the runtime refuses falls back to the
// English separators, a comma group and a point decimal.
function moneySeparatorsOf(locale: string | undefined): { group: string; decimal: string } {
	try {
		const parts = new Intl.NumberFormat(locale ?? 'en').formatToParts(1234567.5);
		return {
			group: parts.find((part) => part.type === 'group')?.value ?? ',',
			decimal: parts.find((part) => part.type === 'decimal')?.value ?? '.'
		};
	} catch {
		return { group: ',', decimal: '.' };
	}
}

/**
 * Formats an exact amount with its currency code.
 * @param amount decimal text such as "12.5" or "-0.50". A value that is not decimal text, or that carries more decimals than the currency has, throws a RangeError.
 * @param currency the ISO 4217 code.
 * @param pattern the money pattern the entry point renders.
 * @param locale the locale whose grouping and decimal separators the amount carries, en by default, so 4625 reads "EUR 4,625.00" and, in nl-NL, "EUR 4.625,00". Grouping is inserted into the decimal text itself, never through a JavaScript number, so an amount of any length stays exact.
 * @returns the code, a space, then the grouped amount with the currency's own decimals, such as "USD 12.50" or "JPY 1,200".
 */
export function formatMoney(amount: string, currency: string, pattern: MoneyPattern, locale?: string): string {
	const match = decimalText.exec(amount);
	if (match === null) throw new RangeError(`amount is not decimal text: ${amount}`);
	const [, sign, whole = '', fraction = ''] = match;
	const digits = currencyDigits(currency);
	if (fraction.length > digits) {
		throw new RangeError(`amount ${amount} has more decimals than ${currency} carries (${digits})`);
	}
	const { group, decimal } = moneySeparatorsOf(locale);
	const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, group);
	const padded = digits === 0 ? '' : `${decimal}${(fraction + '0'.repeat(digits)).slice(0, digits)}`;
	const shownSign = sign === '-' ? (pattern === 'money-out-in-red-with-a-true-minus' ? trueMinus : '-') : '';
	return `${currency} ${shownSign}${grouped}${padded}`;
}

/**
 * The offset of an ISO 8601 instant from UTC, in minutes.
 * @param iso an instant ending in Z or in a numeric offset such as +01:00.
 * @returns the offset in minutes east of UTC, and throws a RangeError when the text has no offset.
 */
function offsetOf(iso: string): number {
	if (iso.endsWith('Z')) return 0;
	const match = /([+-])(\d{2}):(\d{2})$/.exec(iso);
	if (match === null) throw new RangeError(`moment has no UTC offset: ${iso}`);
	const minutes = Number(match[2]) * 60 + Number(match[3]);
	return match[1] === '-' ? -minutes : minutes;
}

/**
 * The zone label of an offset.
 * @param offset minutes east of UTC.
 * @returns UTC for zero, otherwise UTC, a sign and hh:mm, such as UTC+01:00.
 */
function zoneLabelOf(offset: number): string {
	if (offset === 0) return 'UTC';
	const sign = offset < 0 ? '-' : '+';
	const abs = Math.abs(offset);
	return `UTC${sign}${String(Math.floor(abs / 60)).padStart(2, '0')}:${String(abs % 60).padStart(2, '0')}`;
}

/**
 * Formats an instant as the wall-clock time in its own offset.
 * @param iso an ISO 8601 instant with an offset.
 * @param pattern the moment pattern the entry point renders.
 * @param locale the locale of the month names, en-GB by default.
 * @returns the date and time, the time only for the grouped pattern, and the zone on every value for the last pattern.
 */
export function formatMoment(iso: string, pattern: MomentPattern, locale = 'en-GB'): string {
	const instant = Date.parse(iso);
	if (Number.isNaN(instant)) throw new RangeError(`moment is not an ISO 8601 instant: ${iso}`);
	const offset = offsetOf(iso);
	const wall = new Date(instant + offset * 60_000);
	const time = new Intl.DateTimeFormat(locale, { timeZone: 'UTC', hour: '2-digit', minute: '2-digit', hour12: false }).format(wall);
	if (pattern === 'grouped-by-day-so-the-column-is-the-day') return time;
	const day = new Intl.DateTimeFormat(locale, { timeZone: 'UTC', day: 'numeric', month: 'short', year: 'numeric' }).format(wall);
	if (pattern === 'a-time-with-the-zone-on-every-value') return `${day}, ${time} ${zoneLabelOf(offset)}`;
	return `${day}, ${time}`;
}

/**
 * Formats a calendar date, with no time and no zone.
 * @param date an ISO 8601 calendar date such as 2026-12-12.
 * @param locale the locale of the month names, en-GB by default.
 * @returns the day, such as 12 Dec 2026. Throws a RangeError when the text is not a calendar date.
 */
export function formatDay(date: string, locale = 'en-GB'): string {
	if (!/^\d{4}-\d{2}-\d{2}$/.test(date) || Number.isNaN(Date.parse(`${date}T00:00:00Z`))) {
		throw new RangeError(`date is not a calendar date: ${date}`);
	}
	return new Intl.DateTimeFormat(locale, { timeZone: 'UTC', day: 'numeric', month: 'short', year: 'numeric' }).format(
		new Date(`${date}T00:00:00Z`)
	);
}

/**
 * The zone a table states once above its rows, when every value shares one offset.
 * @param isos the instants of the rows.
 * @returns the zone label, or null when there are no instants or their offsets differ.
 */
export function momentZone(isos: readonly string[]): string | null {
	if (isos.length === 0) return null;
	const offsets = new Set(isos.map(offsetOf));
	if (offsets.size !== 1) return null;
	return zoneLabelOf([...offsets][0] ?? 0);
}

/**
 * The cell text of a typed value: money in the entry point's money pattern, a moment in its moment pattern, a calendar date as a day, and every other value as its text.
 * @param kind the column kind the value sits in.
 * @param value the value of the row, or undefined when the row has none.
 * @param formats the money and moment patterns of the entry point.
 * @returns the text the cell shows, empty for no value.
 */
export function cellTextOf(
	kind: DataTableColumnKind,
	value: TemplateValue | undefined,
	formats: { money: MoneyPattern; moment: MomentPattern; locale?: string },
	locale?: string
): string {
	if (value === null || value === undefined) return '';
	if (typeof value === 'object') return formatMoney(value.amount, value.currency, formats.money, locale ?? formats.locale);
	if (kind === 'date-time' && typeof value === 'string') return formatMoment(value, formats.moment);
	if (kind === 'date' && typeof value === 'string') return formatDay(value);
	return String(value);
}

/**
 * The tone of one money amount. The red pattern draws a negative amount in the destructive colour; the other patterns keep every amount neutral.
 * @param amount decimal text, such as "-12.50".
 * @param pattern the money pattern the entry point renders.
 * @returns negative for a minus sign on a non-zero amount under the red pattern, otherwise neutral. Zero reads neutral, even written with a minus.
 */
export function moneyToneOf(amount: string, pattern: MoneyPattern): 'negative' | 'neutral' {
	if (pattern !== 'money-out-in-red-with-a-true-minus') return 'neutral';
	return /^-[\d.]*[1-9]/.test(amount) ? 'negative' : 'neutral';
}

/**
 * The one currency a money column holds, for a column total.
 * @param values the values of the column, one per row.
 * @returns the currency when every money value shares it, or null when there is none or they differ.
 */
export function sharedCurrencyOf(values: readonly (TemplateValue | undefined)[]): string | null {
	const currencies = new Set<string>();
	for (const value of values) {
		if (typeof value === 'object' && value !== null) currencies.add(value.currency);
	}
	return currencies.size === 1 ? [...currencies][0] ?? null : null;
}

/**
 * The zone a table states once above its rows, from the moment columns of the rows.
 * @param rows the rows of the table.
 * @param names the names of the moment columns.
 * @param moment the moment pattern the entry point renders.
 * @returns the zone label when the pattern states the zone once and every instant shares one offset; otherwise null.
 */
export function tableZoneOf(
	rows: readonly Readonly<Record<string, TemplateValue>>[],
	names: readonly string[],
	moment: MomentPattern
): string | null {
	if (moment !== 'one-form-per-table-with-the-zone-stated-once') return null;
	return momentZone(
		rows.flatMap((row) =>
			names.flatMap((name) => {
				const value = row[name];
				return typeof value === 'string' ? [value] : [];
			})
		)
	);
}
