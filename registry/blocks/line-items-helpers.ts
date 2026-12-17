// Pure helpers of the LineItemsEditor item: the row model, the exact arithmetic of the money columns, and the checks of each cell.
// A row is a record of text as typed, keyed by column name. Every row also carries a hidden id under lineIdKey, which keeps
// its identity through moves, removals and undo, so the editor keys its rows and its focus by it and never by index.

import type { DecimalText } from './table-helpers.js';
import { compareDecimalText, sumDecimalText } from './table-helpers.js';
import { parseMoneyText } from './money-input-helpers.js';
import { currencyDigits } from './value-format.js';

/** A line: the text of each cell by column name, and the hidden id under lineIdKey. */
export type LineItem = Record<string, string>;

/** The key of the hidden id of a line. Column names must not use it; the editor never draws it. */
export const lineIdKey = '$lineId';

/** The kinds a column can hold. Money cells sum exactly; quantity cells are whole numbers above zero. */
export type LineItemColumnKind = 'text' | 'money' | 'quantity' | 'choice';

/** A column of the grid. Its name is the key of the cell text in each line. */
export interface LineItemColumn {
	name: string;
	kind: LineItemColumnKind;
	/** A required cell must hold text. */
	required?: boolean | undefined;
	/** The values of a choice column. */
	choices?: readonly string[] | undefined;
	width?: 'narrow' | 'wide' | undefined;
}

/** Why a cell is wrong. One code per cell, the first check that fails. */
export type LineItemErrorCode = 'required' | 'invalid-amount' | 'too-many-decimals' | 'negative' | 'invalid-quantity';

/** A cell that is wrong, by line index and column name. */
export interface LineItemCellError {
	rowIndex: number;
	column: string;
	code: LineItemErrorCode;
}

/** The total of one money column. Cells that do not parse are left out and counted in skipped. */
export interface LineTotal {
	total: DecimalText;
	skipped: number;
}

/** The debit and credit totals of a journal and their exact difference. */
export interface LineBalance {
	debit: DecimalText;
	credit: DecimalText;
	/** debit minus credit, exactly, with the currency's decimals when it has any digits. */
	difference: DecimalText;
	/** True only when the difference is exactly zero. */
	balanced: boolean;
}

let lastLineId = 0;

/**
 * A new hidden id for a line. The counter only grows within one page session, so ids never repeat; the editor
 * assigns one to a line when it is added or when the consumer supplies a line without one.
 * @returns a new id, such as "line-1".
 */
export function newLineId(): string {
	lastLineId += 1;
	return `line-${lastLineId}`;
}

/**
 * The lines with an id each. Lines that already carry one are kept as they are.
 * @param rows the lines the consumer supplied.
 * @returns the same array when every line has an id, otherwise a new array with the missing ids assigned.
 */
export function withLineIds(rows: readonly LineItem[]): LineItem[] {
	if (rows.every((row) => typeof row[lineIdKey] === 'string' && row[lineIdKey] !== '')) return [...rows];
	return rows.map((row) => (typeof row[lineIdKey] === 'string' && row[lineIdKey] !== '' ? row : { ...row, [lineIdKey]: newLineId() }));
}

/**
 * The text of one cell. A missing cell is the empty text.
 * @param row the line.
 * @param column the column name.
 * @returns the cell text as typed.
 */
export function cellTextOf(row: LineItem, column: string): string {
	return row[column] ?? '';
}

/**
 * The exact total of one money column in the currency's decimals.
 * @param rows the lines.
 * @param column the money column.
 * @param currency the ISO 4217 code of the column.
 * @param locale the locale of the money separators. en-GB by default.
 * @returns the total, which is "0" for no lines, and the number of cells that do not parse (empty cells included).
 */
export function lineTotal(rows: readonly LineItem[], column: string, currency: string, locale = 'en-GB'): LineTotal {
	const amounts: DecimalText[] = [];
	let skipped = 0;
	for (const row of rows) {
		const parsed = parseMoneyText(cellTextOf(row, column), currency, { allowNegative: true, locale });
		if (parsed.ok) amounts.push(parsed.amount);
		else skipped += 1;
	}
	return { total: sumDecimalText(amounts), skipped };
}

/**
 * Pads the fraction of a difference to the currency's decimals, so 0.1 in USD draws as 0.10. Integers stay whole.
 * @param amount exact decimal text.
 * @param currency the ISO 4217 code.
 * @returns the amount with the currency's own number of decimals when it has a fraction.
 */
function withCurrencyDecimals(amount: DecimalText, currency: string): DecimalText {
	const digits = currencyDigits(currency);
	const dot = amount.indexOf('.');
	if (dot === -1 || digits === 0) return amount;
	const fraction = amount.slice(dot + 1);
	return fraction.length >= digits ? amount : `${amount}${'0'.repeat(digits - fraction.length)}`;
}

/**
 * The debit and credit totals of a journal and their difference, in exact decimal arithmetic.
 * @param rows the lines.
 * @param debitColumn the debit money column.
 * @param creditColumn the credit money column.
 * @param currency the ISO 4217 code of both columns.
 * @param locale the locale of the money separators. en-GB by default.
 * @returns the two totals, debit minus credit, and whether the difference is exactly zero. Balanced is never true for a difference that is not zero.
 */
export function balanceOf(
	rows: readonly LineItem[],
	debitColumn: string,
	creditColumn: string,
	currency: string,
	locale = 'en-GB'
): LineBalance {
	const debit = lineTotal(rows, debitColumn, currency, locale).total;
	const credit = lineTotal(rows, creditColumn, currency, locale).total;
	const negatedCredit = credit === '0' ? '0' : credit.startsWith('-') ? credit.slice(1) : `-${credit}`;
	const difference = withCurrencyDecimals(sumDecimalText([debit, negatedCredit]), currency);
	return { debit, credit, difference, balanced: compareDecimalText(difference, '0') === 0 };
}

/**
 * Checks every cell of every line. A cell gets at most one error, the first check it fails.
 * @param rows the lines.
 * @param columns the columns, in order.
 * @param currency the ISO 4217 code of the money columns.
 * @param locale the locale of the money separators. en-GB by default.
 * @returns the errors in reading order. Empty when every cell is valid.
 *
 * Money: required when the column requires it; otherwise an amount that parses, with its code from parseMoneyText (negative is refused here). Quantity: a whole number above zero, where "0", "1.5" and "-2" are invalid. Text and choice: required only.
 */
export function validateRows(
	rows: readonly LineItem[],
	columns: readonly LineItemColumn[],
	currency: string,
	locale = 'en-GB'
): LineItemCellError[] {
	const errors: LineItemCellError[] = [];
	rows.forEach((row, rowIndex) => {
		for (const column of columns) {
			const text = cellTextOf(row, column.name).trim();
			const code = codeOf(text, column, currency, locale);
			if (code !== undefined) errors.push({ rowIndex, column: column.name, code });
		}
	});
	return errors;
}

function codeOf(text: string, column: LineItemColumn, currency: string, locale: string): LineItemErrorCode | undefined {
	if (text === '') return column.required ? 'required' : undefined;
	if (column.kind === 'money') {
		const parsed = parseMoneyText(text, currency, { locale });
		if (parsed.ok) return undefined;
		if (parsed.code === 'empty') return column.required ? 'required' : undefined;
		if (parsed.code === 'invalid') return 'invalid-amount';
		return parsed.code;
	}
	if (column.kind === 'quantity') return /^[1-9]\d*$/.test(text) ? undefined : 'invalid-quantity';
	return undefined;
}

/**
 * Adds an empty line at the end.
 * @param rows the lines.
 * @param columns the columns; every one gets an empty cell.
 * @param max the most lines allowed. Omitted for no limit.
 * @returns a new array with the line added, or the same array when the list already holds max lines.
 */
export function addRow(rows: readonly LineItem[], columns: readonly LineItemColumn[], max?: number): LineItem[] {
	if (max !== undefined && rows.length >= max) return rows as LineItem[];
	const row: LineItem = { [lineIdKey]: newLineId() };
	for (const column of columns) row[column.name] = '';
	return [...rows, row];
}

/**
 * Removes the line at an index.
 * @param rows the lines.
 * @param index the index of the line. An index outside the list changes nothing.
 * @param min the fewest lines allowed. Omitted for no limit.
 * @returns a new array without the line, or the same array when the index is out of range or the list already holds min lines.
 */
export function removeRow(rows: readonly LineItem[], index: number, min?: number): LineItem[] {
	if (!Number.isInteger(index) || index < 0 || index >= rows.length) return rows as LineItem[];
	if (min !== undefined && rows.length <= min) return rows as LineItem[];
	return rows.filter((_, position) => position !== index);
}

/**
 * Puts a removed line back at its index, which is how undo restores it.
 * @param rows the lines now.
 * @param row the removed line, with its id.
 * @param index the index it held. An index past the end appends it.
 * @returns a new array with the line inserted, or the same array when a line with its id is already there.
 */
export function restoreRow(rows: readonly LineItem[], row: LineItem, index: number): LineItem[] {
	if (rows.some((existing) => existing[lineIdKey] === row[lineIdKey])) return rows as LineItem[];
	const at = Math.min(Math.max(index, 0), rows.length);
	return [...rows.slice(0, at), row, ...rows.slice(at)];
}

/**
 * Moves the line at one index to another.
 * @param rows the lines.
 * @param from the index of the line to move.
 * @param to the index it moves to.
 * @returns a new array in the new order, or the same array when either index is out of range or they are equal.
 */
export function moveRow(rows: readonly LineItem[], from: number, to: number): LineItem[] {
	const inRange = (index: number) => Number.isInteger(index) && index >= 0 && index < rows.length;
	if (!inRange(from) || !inRange(to) || from === to) return rows as LineItem[];
	const next = [...rows];
	const [moved] = next.splice(from, 1);
	if (moved === undefined) return rows as LineItem[];
	next.splice(to, 0, moved);
	return next;
}

/**
 * The element id of one cell, from the editor's base id. A form error summary links to a failed cell with it.
 * @param baseId the id prop of the editor, or the id it generated.
 * @param rowIndex the zero-based line index.
 * @param columnIndex the zero-based column index in the editor's columns.
 * @returns the id of the cell's control.
 */
export function lineCellId(baseId: string, rowIndex: number, columnIndex: number): string {
	return `${baseId}-cell-${rowIndex}-${columnIndex}`;
}
