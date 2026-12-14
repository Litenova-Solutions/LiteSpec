// Pure rules of the home page template: how one summary figure is drawn. The
// template draws the text this returns and decides nothing itself.

import type { DataTableColumnKind } from './table-helpers.js';
import { formatDay, formatMoment, formatMoney, type MomentPattern, type MoneyPattern, type TemplateValue } from './value-format.js';

/** The money and moment patterns of the entry point that a figure is drawn in. */
export interface HomeFigureFormats {
	money: MoneyPattern;
	moment: MomentPattern;
	locale?: string | undefined;
}

/**
 * The text of one summary figure. Money is formatted by the money pattern, and a date
 * by the day or moment format; any other value is drawn as its text.
 * @param kind the kind of the figure.
 * @param value the value the route passes.
 * @param formats the money and moment patterns of the entry point.
 * @returns the text, or undefined when the figure has no value.
 */
export function homeFigureText(
	kind: DataTableColumnKind,
	value: TemplateValue,
	formats: HomeFigureFormats,
): string | undefined {
	if (value === null) return undefined;
	if (typeof value === 'object') return formatMoney(value.amount, value.currency, formats.money, formats.locale);
	if (typeof value === 'string' && kind === 'date-time') return formatMoment(value, formats.moment);
	if (typeof value === 'string' && kind === 'date') return formatDay(value);
	return String(value);
}
