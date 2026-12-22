// Pure helpers of the FactList item: the text a fact value draws, by its column kind.
// Detail pages and the review of a wizard format their facts here, so one record reads the same in both.

import type { DataTableColumnKind } from './table-helpers.js';
import type { MomentPattern, MoneyPattern, TemplateValue } from './value-format.js';
import { formatDay, formatMoment, formatMoney } from './value-format.js';

/** One fact to draw: its label, its column kind and its value. A change link returns the reader to the step or field that sets it. */
export interface FactListItem {
	name: string;
	kind: DataTableColumnKind;
	label: string;
	value: TemplateValue;
	/** Address of the change link. Draws an anchor. */
	changeHref?: string | undefined;
	/** Text of the change link. Required with changeHref or onChange. */
	changeLabel?: string | undefined;
	/** Runs when the change link is pressed. Draws a button; used where the change stays on the page. */
	onChange?: (() => void) | undefined;
}

/** The patterns the facts of a record format their money and moments by. */
export interface FactListEntryFormats {
	money: MoneyPattern;
	moment: MomentPattern;
	locale?: string | undefined;
}

/**
 * The text of a fact value when it is not a status. A money value is formatted in the entry point's money pattern, a moment and a day by their kinds, and any other value as it is.
 * @param kind the column kind of the fact.
 * @param value the value of the fact, not null.
 * @param formats the money and moment patterns of the entry point.
 * @returns the text the fact draws.
 */
export function factTextOf(kind: DataTableColumnKind, value: TemplateValue, formats: FactListEntryFormats): string {
	if (typeof value === 'object' && value !== null) {
		return formatMoney(value.amount, value.currency, formats.money, formats.locale);
	}
	if (typeof value !== 'string') return String(value);
	if (kind === 'date-time') return formatMoment(value, formats.moment);
	if (kind === 'date') return formatDay(value);
	return value;
}

/**
 * The plain text of a value, used to look up a choice or a tone of a status.
 * @param value the value of the fact.
 * @returns the text, the empty string for no value, and the currency and amount for money.
 */
export function rawTextOf(value: TemplateValue | undefined): string {
	if (value === null || value === undefined) return '';
	if (typeof value === 'object') return `${value.currency} ${value.amount}`;
	return String(value);
}

/**
 * Whether a fact has no value to draw, so it draws a dash.
 * @param value the value of the fact.
 * @returns true for no value, null, or an empty text. False and zero are values.
 */
export function isNoFactValue(value: TemplateValue | undefined): boolean {
	return value === null || value === undefined || value === '';
}
