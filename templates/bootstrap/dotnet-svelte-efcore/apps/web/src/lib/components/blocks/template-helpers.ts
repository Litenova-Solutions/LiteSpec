// Shared helpers of the page templates (ListPage and the ten others). Every
// template draws one of the same state tokens, reads one command shape, and
// chooses its filter control and column priority by the same rules.

import type { DataTableColumnKind, DataTableColumnPriority } from './table-helpers.js';
import type { UploadedFile, UploadRules } from './file-upload-helpers.js';
import type { LineItem, LineItemColumn, LineItemErrorCode } from './line-items-helpers.js';
import { lineCellId, lineIdKey, validateRows } from './line-items-helpers.js';
import type { Money, MoneyPattern, TemplateValue } from './value-format.js';
import { formatMoney } from './value-format.js';

/**
 * The nine display state tokens a screen record names. The guard states are not among them: they come from session and tenancy, never from a screen record or the address.
 */
export const recordStateTokens = [
	'loading',
	'empty',
	'first-use',
	'no-results',
	'not-found',
	'forbidden',
	'error',
	'submitting',
	'refused'
] as const;

export type RecordStateToken = (typeof recordStateTokens)[number];

/** The state tokens a template draws, as the screen record names them, plus ready and the two guard states. */
export const templateStates = ['ready', ...recordStateTokens, 'signedOut', 'noBusiness'] as const;

export type TemplateState = (typeof templateStates)[number];

/** One command the page offers in its one command zone. */
export interface TemplateCommand {
	/** The use case id. Drawn as data-command on the control. */
	id: string;
	label: string;
	href?: string;
	onclick?: () => void;
	/** Marks the single primary control of the zone. */
	primary?: boolean;
	/** Draws the control disabled, for a command the page cannot run yet, such as an import whose review lists an error. */
	disabled?: boolean;
}

/** Whether a value is one of the state tokens. */
export function isTemplateState(value: string | null): value is TemplateState {
	return value !== null && (templateStates as readonly string[]).includes(value);
}

/**
 * The state a page is forced into by the address, for the state sweep.
 * @param search the query string of the address, with or without the leading ?.
 * @param allowed the states the template can draw.
 * @returns the token from litespec-state when the template can draw it, otherwise null.
 */
export function forcedStateOf(search: string, allowed: readonly TemplateState[]): TemplateState | null {
	const value = new URLSearchParams(search).get('litespec-state');
	if (!isTemplateState(value)) return null;
	// Guard states come from session and tenancy, never from the address, so the sweep never forces one.
	if (value === 'signedOut' || value === 'noBusiness') return null;
	return allowed.includes(value) ? value : null;
}

/**
 * Reads the forced state from the browser address. Call it in an effect, so the server never reads the address.
 * @param allowed the states the template can draw.
 * @returns the forced state, or null when the address names none the template can draw.
 */
export function readForcedState(allowed: readonly TemplateState[]): TemplateState | null {
	return forcedStateOf(window.location.search, allowed);
}

/** The filter control a choice input gets: tabs up to five choices, a facet above. */
export type FilterControl = 'none' | 'tabs' | 'facet';

/**
 * @param choiceCount the number of choices the input offers.
 * @returns none for no choices, tabs for one to five, facet for six or more.
 */
export function filterControlOf(choiceCount: number): FilterControl {
	if (choiceCount <= 0) return 'none';
	return choiceCount <= 5 ? 'tabs' : 'facet';
}

/**
 * The container-size priority of a list column, from its kind.
 * @param kind the column kind.
 * @param firstText true for the first text column, which names the row.
 * @param identity true for the column the contract names as the row identity, or for the first id column when the list has no text column. It stays primary, so row links remain visible at phone width.
 * @returns primary for the identity column, the row name, money and status; secondary for other text, quantity and dates; optional for ids.
 */
export function listColumnPriorityOf(
	kind: DataTableColumnKind,
	firstText: boolean,
	identity: boolean = false,
): DataTableColumnPriority {
	if (identity) return 'primary';
	if (kind === 'id') return 'optional';
	if (kind === 'money' || kind === 'status') return 'primary';
	if (kind === 'text') return firstText ? 'primary' : 'secondary';
	return 'secondary';
}

// ---- Forms (FormPage) ----

/** The record type of a form field, verbatim from the screen contract. */
export type FormFieldKind =
	| 'text'
	| 'integer'
	| 'decimal'
	| 'money'
	| 'boolean'
	| 'date'
	| 'date-time'
	| 'duration'
	| 'email'
	| 'choice'
	| 'id'
	| 'file'
	| 'object'
	| 'list';

/** One caller input of a form, in record order. Its fields are the nested inputs of an object. */
/** A refusal of a command: the sentence, and the field the rule governs when it governs one. */
export interface FormRefusal {
	// The field the rule governs. The sentence sits beside it; without one, the sentence stands in the summary alone.
	field?: string;
	text: string;
}

export interface FormField {
	name: string;
	kind: FormFieldKind;
	required: boolean;
	choices?: readonly string[];
	multiple?: boolean;
	identifies?: string;
	contentTypes?: readonly string[];
	maxSize?: number;
	fields?: readonly FormField[];
	item?: FormField;
	// The route parameter that supplies this id field. A route-bound field is never drawn, and the route fills it.
	fromRoute?: string;
}

/** One caller input as the generated screen contract states it: the same shape a form field holds. */
export type ScreenFormField = FormField;

/** One submitted command of a form or wizard screen, with the fields the caller sets. The first entry is also the screen's form. */
export interface FormContractEntry {
	command: string;
	fields: readonly ScreenFormField[];
}

/** One report query of a report screen, with its parameters, columns and exports. The first entry is also the screen's report. */
export interface ReportContractEntry {
	query?: string;
	parameters: readonly ScreenFormField[];
	columns: readonly { name: string; kind: DataTableColumnKind }[];
	exports: readonly string[];
}

/** One decision branch of a workbench screen: its name, its label and the use cases it offers. */
export interface WorkbenchModeEntry {
	name: string;
	label: string;
	offers: readonly string[];
}

/** The control a form field draws. */
export type FormControl =
	| 'input'
	| 'email'
	| 'numeric'
	| 'money'
	| 'checkbox'
	| 'date-input'
	| 'date-time'
	| 'duration'
	| 'radio-group'
	| 'select'
	| 'combobox'
	| 'checkbox-group'
	| 'multi-select-combobox'
	| 'reference-combobox'
	| 'field-group'
	| 'line-items'
	| 'file-upload';

/** The value of one form field: text, a choice or a checkbox, exact money, the values of several choices, a file, or the lines of a list. */
export type FormValue = TemplateValue | string[] | UploadedFile | LineItem[];

/** The draft of a form, by field name. A nested field of an object is keyed by its path, such as address.city. */
export type FormValues = Record<string, FormValue>;

/**
 * The fields a form draws: every field except the route-bound ones, in record order.
 * @param fields the form fields in record order.
 * @returns the fields the caller sets.
 */
export function drawnFieldsOf(fields: readonly FormField[]): FormField[] {
	return fields.filter((field) => field.fromRoute === undefined);
}

/**
 * The names of the route-bound fields: the fields the route fills and the form never reads.
 * @param fields the form fields in record order.
 * @returns the names of the fields with a route parameter.
 */
export function routeBoundNamesOf(fields: readonly FormField[]): string[] {
	return fields.filter((field) => field.fromRoute !== undefined).map((field) => field.name);
}

/**
 * The control of a choice input from its option count. The thresholds are default strength (plan Appendix C).
 * @param count the number of choices the input offers.
 * @param multiple true when the input takes several values.
 * @returns input for no choices. For one value: a radio group up to five choices, a select up to fifteen, a combobox above.
 * For several values: a checkbox group up to seven choices, a multi-select combobox above.
 */
export function choiceControlOf(count: number, multiple: boolean): FormControl {
	if (count <= 0) return 'input';
	if (multiple) return count <= 7 ? 'checkbox-group' : 'multi-select-combobox';
	if (count <= 5) return 'radio-group';
	return count <= 15 ? 'select' : 'combobox';
}

/**
 * The control a form field draws, from its record type (plan Appendix C).
 * @param field the form field from the screen contract.
 * @returns the control. An id with no aggregate it identifies, and a choice with no choices, draw a plain input.
 */
export function controlOf(field: FormField): FormControl {
	switch (field.kind) {
		case 'text':
			return 'input';
		case 'email':
			return 'email';
		case 'integer':
		case 'decimal':
			return 'numeric';
		case 'money':
			return 'money';
		case 'boolean':
			return 'checkbox';
		case 'date':
			return 'date-input';
		case 'date-time':
			return 'date-time';
		case 'duration':
			return 'duration';
		case 'choice':
			return choiceControlOf(field.choices?.length ?? 0, field.multiple === true);
		case 'id':
			return field.identifies === undefined ? 'input' : 'reference-combobox';
		case 'file':
			return 'file-upload';
		case 'object':
			return 'field-group';
		case 'list':
			return 'line-items';
	}
}

/**
 * The columns of a list of objects, one per nested field of its item, in record order. Text and email are text; integer is a
 * quantity; money and decimal are money; a single choice is a choice; any other kind is text.
 * @param field the list field from the screen contract.
 * @returns the grid columns the line editor draws.
 */
export function lineColumnsOf(field: FormField): LineItemColumn[] {
	return (field.item?.fields ?? []).map((child): LineItemColumn => {
		const required = child.required;
		switch (child.kind) {
			case 'integer':
				return { name: child.name, kind: 'quantity', required };
			case 'money':
			case 'decimal':
				return { name: child.name, kind: 'money', required };
			case 'choice':
				if (child.multiple !== true && child.choices !== undefined) {
					return { name: child.name, kind: 'choice', required, choices: child.choices };
				}
				return { name: child.name, kind: 'text', required };
			default:
				return { name: child.name, kind: 'text', required };
		}
	});
}

/**
 * The rules a file field passes before it uploads. The accept list is the field's content types; the largest size is its maxSize in bytes.
 * @param field the file field from the screen contract.
 * @returns the upload rules. A field with no maxSize has no limit.
 */
export function uploadRulesOf(field: FormField): UploadRules {
	return { accept: field.contentTypes ?? [], maxBytes: field.maxSize ?? Number.POSITIVE_INFINITY };
}

/** Whether a value is a file the form holds. */
export function isFileValue(value: FormValue | undefined): value is UploadedFile {
	return typeof value === 'object' && value !== null && !Array.isArray(value) && 'size' in value && 'name' in value;
}

/** Whether a value is the lines of a list: an array whose items are objects. An empty array is both lines and empty. */
export function isLinesValue(value: FormValue | undefined): value is LineItem[] {
	return Array.isArray(value) && value.every((item) => typeof item === 'object' && item !== null);
}

/**
 * The file of a file field, or null when the draft holds none.
 * @param value the value of the field.
 * @returns the file, or null.
 */
export function fileValueOf(value: FormValue | undefined): UploadedFile | null {
	return isFileValue(value) ? value : null;
}

/**
 * The lines of a list field, or an empty list when the draft holds none.
 * @param value the value of the field.
 * @returns the lines, each with its hidden id.
 */
export function linesValueOf(value: FormValue | undefined): LineItem[] {
	return isLinesValue(value) ? value : [];
}

/** The lines a submit sends: the same cells, without the hidden id the editor keys its rows by. */
function withoutLineIds(row: LineItem): LineItem {
	return Object.fromEntries(Object.entries(row).filter(([key]) => key !== lineIdKey));
}

/**
 * The values a submit sends to the route. The hidden line ids of a list are removed, so the route sees only the cells.
 * @param values the draft as the user left it.
 * @returns a new draft with each list's lines stripped of their hidden ids.
 */
export function payloadOf(values: FormValues): FormValues {
	return Object.fromEntries(
		Object.entries(values).map(([name, value]): [string, FormValue] => [
			name,
			isLinesValue(value) ? value.map(withoutLineIds) : value,
		]),
	);
}

/** The text of one cell of a line, keyed the way the error summary and the editor both read it: `<list>.<row>.<column>`. */
export function lineCellKeyOf(list: string, row: number, column: string): string {
	return `${list}.${row}.${column}`;
}

/** The parts of a cell key, or null when the key names no cell. */
export function lineCellOf(key: string): { field: string; row: number; column: string } | null {
	const match = /^([^.]+)\.(\d+)\.(.+)$/.exec(key);
	if (match === null) return null;
	return { field: match[1] ?? '', row: Number(match[2]), column: match[3] ?? '' };
}

/**
 * The line errors of one list field, keyed by the cell keys the form keeps: the editor draws each one beside its cell.
 * @param errors the messages of the form by key: a field name, or a cell key.
 * @param list the name of the list field.
 * @returns the cells that fail, with their message.
 */
export function lineErrorsOf(
	errors: Readonly<Record<string, string>>,
	list: string,
): { rowIndex: number; column: string; message: string }[] {
	const found: { rowIndex: number; column: string; message: string }[] = [];
	for (const [key, message] of Object.entries(errors)) {
		const cell = lineCellOf(key);
		if (cell !== null && cell.field === list) found.push({ rowIndex: cell.row, column: cell.column, message });
	}
	return found;
}

/**
 * The id of the control a field draws. The error summary links to it, and a choice group's first input carries it.
 * @param name the field name, or the path of a nested field.
 * @param prefix the id prefix of the form. Defaults to field-, so one form per page needs no prefix.
 * @returns the element id.
 */
export function fieldAnchorOf(name: string, prefix: string = 'field-'): string {
	return `${prefix}${name}`;
}

/**
 * The label of a field, or its last name part when the record gives none.
 * @param name the field name, or the path of a nested field, such as address.city.
 * @param label the label the route gives the field, if any.
 * @returns the label, else the part of the name after the last dot.
 */
export function labelFor(name: string, label: string | undefined): string {
	return label ?? name.slice(name.lastIndexOf('.') + 1);
}

/**
 * The field definition behind a key. A nested key resolves through its parent object.
 * @param fields the form fields in record order.
 * @param key the field name, or the path of a nested field.
 * @returns the field, or a text field with no choices when the key names none.
 */
export function fieldDefinitionOf(fields: readonly FormField[], key: string): FormField {
	const dot = key.indexOf('.');
	const top = fields.find((field) => field.name === (dot === -1 ? key : key.slice(0, dot)));
	if (dot === -1) return top ?? { name: key, kind: 'text', required: false };
	const child = top?.fields?.find((field) => field.name === key.slice(dot + 1));
	return child ?? { name: key, kind: 'text', required: false };
}

/**
 * The text of a draft value for a text-like control.
 * @param value the value of the field.
 * @returns the text, or an empty string when the value is not text.
 */
export function textValueOf(value: FormValue | undefined): string {
	return typeof value === 'string' ? value : '';
}

/**
 * The chosen values of a draft value for a choice group.
 * @param value the value of the field.
 * @returns the chosen values, or an empty list when the value is not a list.
 */
export function listValueOf(value: FormValue | undefined): string[] {
	if (!Array.isArray(value) || isLinesValue(value)) return [];
	return value as string[];
}

/**
 * The text a choice shows: the route's text for it, or the value itself when the route gives none.
 * @param choices the route's text by choice value, if any.
 * @param choice the choice value.
 * @returns the text of the choice.
 */
export function choiceLabelOf(choices: Readonly<Record<string, string>> | undefined, choice: string): string {
	return choices?.[choice] ?? choice;
}

/** The two parts of a money field while the user types. */
export interface MoneyDraft {
	amount: string;
	currency: string;
}

/**
 * The two parts of a money value, for the inputs of a money field.
 * @param value the value of the field.
 * @returns the amount and currency of a money value, or two empty parts when the value holds no money.
 */
export function moneyPartsOf(value: FormValue | undefined): MoneyDraft {
	if (isMoney(value)) return { amount: value.amount, currency: value.currency };
	return { amount: '', currency: '' };
}

/**
 * The money value a draft becomes. It is a value only once both parts are filled; the currency is trimmed and upper-cased.
 * @param draft the two parts as the user left them.
 * @returns the money value, or null while either part is blank.
 */
export function moneyFromDraft(draft: MoneyDraft): Money | null {
	const amount = draft.amount.trim();
	const currency = draft.currency.trim();
	if (amount === '' || currency === '') return null;
	return { amount, currency: currency.toUpperCase() };
}

/**
 * The line a money field shows under its inputs: the value formatted in the entry point's money pattern.
 * @param value the value of the field.
 * @param pattern the money pattern of the entry point.
 * @param locale the locale whose grouping and decimal separators the amount carries. Without one, the English separators draw.
 * @returns the formatted value, or undefined when the value holds no money or the amount is not decimal text.
 */
export function moneyPreviewOf(value: FormValue | undefined, pattern: MoneyPattern, locale?: string): string | undefined {
	if (!isMoney(value)) return undefined;
	try {
		return formatMoney(value.amount, value.currency, pattern, locale);
	} catch {
		return undefined;
	}
}

/**
 * Whether a field label already names a money part as a whole word, such as "VAT Amount" naming the amount part.
 * The part label then draws screen-reader only, so the input keeps its label without repeating the word under the legend.
 * @param labelText the label of the field.
 * @param part the name of the money part, such as Amount.
 * @returns true when the part stands in the label apart from letters and digits, false when it is absent, sits inside a word, or is blank.
 */
export function namesPartAsWord(labelText: string, part: string): boolean {
	if (part.trim() === '') return false;
	const escaped = part.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
	return new RegExp(`(?<![\\p{L}\\p{N}])${escaped}(?![\\p{L}\\p{N}])`, 'iu').test(labelText);
}

/**
 * The chosen values of a choice group after one box changes. The result keeps the record order of the choices.
 * @param choices the choice values in record order.
 * @param current the values chosen before the change.
 * @param choice the choice the user changed.
 * @param checked true when the user ticked it, false when the user cleared it.
 * @returns the chosen values in record order.
 */
export function toggledChoicesOf(
	choices: readonly string[],
	current: readonly string[],
	choice: string,
	checked: boolean,
): string[] {
	return choices.filter((item) => (item === choice ? checked : current.includes(item)));
}

/** The input type of a text-like field, from its record type. */
export function inputTypeOf(field: FormField): 'email' | 'datetime-local' | 'text' {
	if (field.kind === 'email') return 'email';
	if (field.kind === 'date-time') return 'datetime-local';
	return 'text';
}

/** The input mode of a numeric field, from its record type. */
export function inputModeOf(field: FormField): 'numeric' | 'decimal' | undefined {
	if (field.kind === 'integer') return 'numeric';
	if (field.kind === 'decimal') return 'decimal';
	return undefined;
}

/** The checks of one list that draws a line editor: its currency and the text of each cell error. */
export interface LineValidation {
	currency: string;
	errors: Readonly<Record<LineItemErrorCode, string>>;
}

/** The sentences a form states for a missing value and a value of the wrong shape. */
export interface FieldMessages {
	required: (label: string) => string;
	invalid: (label: string) => string;
	// The checks of each list that draws a line editor, by list name. A list with none is checked for being filled only.
	lines?: Readonly<Record<string, LineValidation>>;
}

/**
 * The checks of the lists that draw a line editor, from the route's line configuration.
 * @param lineItems the line configuration of each list, by list name.
 * @returns the currency and cell error text of each list.
 */
export function lineValidationsOf(
	lineItems: Readonly<Record<string, { currency: string; labels: { errors: Readonly<Record<LineItemErrorCode, string>> } }>> = {},
): Record<string, LineValidation> {
	return Object.fromEntries(
		Object.entries(lineItems).map(([name, config]): [string, LineValidation] => [
			name,
			{ currency: config.currency, errors: config.labels.errors },
		]),
	);
}

/**
 * Whether a value holds nothing. A checkbox value and a file are never empty; a money value is empty when either part is.
 * @param value the value of a field, or undefined when the draft has none.
 * @returns true for no value, a blank text, an empty list (of choices or lines), or money missing its amount or currency.
 */
export function isEmptyValue(value: FormValue | undefined): boolean {
	if (value === undefined || value === null) return true;
	if (typeof value === 'string') return value.trim() === '';
	if (typeof value === 'boolean') return false;
	if (Array.isArray(value)) return value.length === 0;
	if (!isMoney(value)) return false;
	return value.amount.trim() === '' || value.currency.trim() === '';
}

function isMoney(value: FormValue | undefined): value is Money {
	return typeof value === 'object' && value !== null && !Array.isArray(value) && 'amount' in value;
}

/**
 * Whether a money value is exact: a three-letter currency code and an amount the currency can carry.
 * @param money the amount and currency the draft holds.
 * @returns true when formatMoney accepts it, false when the amount is not decimal text or has more decimals than the currency.
 */
export function isMoneyExact(money: Money): boolean {
	if (!/^[A-Z]{3}$/.test(money.currency)) return false;
	try {
		formatMoney(money.amount, money.currency, 'code-and-the-currency-s-own-decimals');
		return true;
	} catch {
		return false;
	}
}

/**
 * Whether text is an ISO 8601 instant with its UTC offset, such as 2026-12-14T09:30:00+01:00. A date-time field holds one.
 * @param text the text the draft holds.
 * @returns true when the text has that shape and names a moment the runtime reads.
 */
export function isInstantText(text: string): boolean {
	return /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d{1,9})?)?(Z|[+-]\d{2}:\d{2})$/.test(text) && !Number.isNaN(Date.parse(text));
}

/**
 * Whether a filled value has the shape its kind states. An empty value is not checked here; the required rule checks it.
 * @param field the form field.
 * @param value the value of the field.
 * @returns true when the value is well formed for the kind: a whole number for integer, a decimal for decimal, an address for email, exact money for money,
 * an instant with its offset for date-time, and one of the declared choices for choice. A date-time that holds null is not well formed: its wall time does not resolve.
 */
export function isWellFormed(field: FormField, value: FormValue | undefined): boolean {
	if (field.kind === 'date-time') {
		if (value === null) return false;
		return isEmptyValue(value) || (typeof value === 'string' && isInstantText(value));
	}
	if (isEmptyValue(value)) return true;
	switch (field.kind) {
		case 'integer':
			return typeof value === 'string' && /^-?\d+$/.test(value.trim());
		case 'decimal':
			return typeof value === 'string' && /^-?\d+(\.\d+)?$/.test(value.trim());
		case 'email':
			return typeof value === 'string' && /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value.trim());
		case 'money':
			return isMoney(value) && isMoneyExact(value);
		case 'choice': {
			const choices = field.choices ?? [];
			if (field.multiple === true) {
				const values: readonly unknown[] = Array.isArray(value) ? value : [value];
				return values.every((item) => typeof item === 'string' && choices.includes(item));
			}
			return typeof value === 'string' && choices.includes(value);
		}
		default:
			return true;
	}
}

/**
 * The messages of the fields that fail validation, checked on submit in record order.
 * A list of objects is checked for being filled when required, and each cell of its lines is checked by its line
 * configuration; a failed cell keeps its message under its cell key (see lineCellKeyOf). Object fields are not checked here;
 * their nested inputs are a recorded gap.
 * @param fields the form fields in record order.
 * @param values the draft.
 * @param labelOf the label of a field, by name. A cell is labelled by its column's path, such as expenses.amount.
 * @param messages the required and invalid sentences, and the line checks.
 * @returns the message of each failing field or cell, by key. Empty when the draft passes.
 */
export function validationErrorsOf(
	fields: readonly FormField[],
	values: FormValues,
	labelOf: (name: string) => string,
	messages: FieldMessages,
): Record<string, string> {
	const errors: Record<string, string> = {};
	for (const field of drawnFieldsOf(fields)) {
		if (field.kind === 'object') continue;
		if (field.kind === 'list') {
			if (field.item?.kind !== 'object') continue;
			const rows = linesValueOf(values[field.name]);
			if (field.required && rows.length === 0) {
				errors[field.name] = messages.required(labelOf(field.name));
				continue;
			}
			const check = messages.lines?.[field.name];
			if (check === undefined) continue;
			for (const cell of validateRows(rows, lineColumnsOf(field), check.currency)) {
				const column = labelOf(`${field.name}.${cell.column}`);
				errors[lineCellKeyOf(field.name, cell.rowIndex, cell.column)] =
					`${column}, line ${cell.rowIndex + 1}: ${check.errors[cell.code]}`;
			}
			continue;
		}
		const value = values[field.name];
		const missing = field.kind === 'boolean' ? value !== true : isEmptyValue(value);
		if (field.required && missing) errors[field.name] = messages.required(labelOf(field.name));
		else if (!isWellFormed(field, value)) errors[field.name] = messages.invalid(labelOf(field.name));
	}
	return errors;
}

/**
 * One entry of the error summary. A field of null names no field; its text stands alone.
 * A failed cell of a list names the list and carries its row and column; the summary links to the list.
 */
export interface FormErrorItem {
	field: string | null;
	text: string;
	cell?: { row: number; column: string };
}

/**
 * The entries of the error summary, each message once. The refusal replaces the route's error for its field.
 * A route-bound field has no entry of its own: its message stands alone, as a message that names no field.
 * @param fields the form fields in record order.
 * @param errors the messages by field name, and by cell key for a list cell.
 * @param refusal the refusal sentence, with the field the rule governs when it names one.
 * @returns the entries in record order, each field's cells after the field, then the messages that name no field.
 */
export function formErrorItemsOf(
	fields: readonly FormField[],
	errors: Readonly<Record<string, string>>,
	refusal?: { field?: string; text: string },
): FormErrorItem[] {
	const texts: Record<string, string> = { ...errors };
	if (refusal?.field !== undefined) texts[refusal.field] = refusal.text;
	const items: FormErrorItem[] = [];
	const placed = new Set<string>();
	for (const field of drawnFieldsOf(fields)) {
		const text = texts[field.name];
		if (text !== undefined) {
			items.push({ field: field.name, text });
			placed.add(field.name);
		}
		for (const [key, cellText] of Object.entries(texts)) {
			const cell = lineCellOf(key);
			if (cell === null || cell.field !== field.name) continue;
			items.push({ field: field.name, text: cellText, cell: { row: cell.row, column: cell.column } });
			placed.add(key);
		}
	}
	for (const [name, text] of Object.entries(texts)) {
		if (!placed.has(name)) items.push({ field: null, text });
	}
	if (refusal !== undefined && refusal.field === undefined) items.push({ field: null, text: refusal.text });
	return items;
}

/**
 * The address the error summary links an entry to: the field's anchor, or the cell of a list entry, which is the cell
 * the editor draws at the row and at the column's place in the list's columns.
 * @param fields the form fields in record order.
 * @param item the entry of the error summary.
 * @param prefix the id prefix of the form. Defaults to field-.
 * @returns the element id, or null for an entry that names no field.
 */
export function summaryTargetOf(fields: readonly FormField[], item: FormErrorItem, prefix: string = 'field-'): string | null {
	if (item.field === null) return null;
	const anchor = fieldAnchorOf(item.field, prefix);
	if (item.cell === undefined) return anchor;
	const field = drawnFieldsOf(fields).find((candidate) => candidate.name === item.field);
	const columnIndex = field === undefined ? -1 : lineColumnsOf(field).findIndex((column) => column.name === item.cell?.column);
	return columnIndex === -1 ? anchor : lineCellId(anchor, item.cell.row, columnIndex);
}

/**
 * The message of each field or cell, by the key the form draws it with: a field name, or a cell key for a list cell.
 * @param items the entries of the error summary.
 * @returns the text by key. Entries that name no field are left out.
 */
export function messagesByFieldOf(items: readonly FormErrorItem[]): Record<string, string> {
	const messages: Record<string, string> = {};
	for (const item of items) {
		if (item.field === null) continue;
		const key = item.cell === undefined ? item.field : lineCellKeyOf(item.field, item.cell.row, item.cell.column);
		messages[key] = item.text;
	}
	return messages;
}

// Two lines are the same when their cells are, whatever their hidden ids.
function sameLine(a: LineItem, b: LineItem): boolean {
	const left = withoutLineIds(a);
	const right = withoutLineIds(b);
	const keys = new Set([...Object.keys(left), ...Object.keys(right)]);
	return [...keys].every((key) => (left[key] ?? '') === (right[key] ?? ''));
}

function sameItem(a: unknown, b: unknown): boolean {
	if (typeof a !== 'object' || a === null || typeof b !== 'object' || b === null) return a === b;
	return sameLine(a as LineItem, b as LineItem);
}

function sameValue(a: FormValue | undefined, b: FormValue | undefined): boolean {
	if (Array.isArray(a) || Array.isArray(b)) {
		if (!Array.isArray(a) || !Array.isArray(b) || a.length !== b.length) return false;
		const left: readonly unknown[] = a;
		const right: readonly unknown[] = b;
		return left.every((item, index) => sameItem(item, right[index]));
	}
	if (isMoney(a) && isMoney(b)) return a.amount === b.amount && a.currency === b.currency;
	if (isFileValue(a) || isFileValue(b)) {
		if (!isFileValue(a) || !isFileValue(b)) return false;
		return a.name === b.name && a.size === b.size && a.type === b.type && a.id === b.id && a.url === b.url;
	}
	return (a ?? null) === (b ?? null);
}

/**
 * Whether the draft differs from its first value. The unsaved-changes guard reads it.
 * @param initial the draft when the form was first drawn.
 * @param current the draft now.
 * @param ignored the names of the fields that take no part, such as the route-bound fields.
 * @returns true when any field other than the ignored ones holds a different value.
 */
export function draftChanged(initial: FormValues, current: FormValues, ignored: readonly string[] = []): boolean {
	const names = new Set([...Object.keys(initial), ...Object.keys(current)]);
	for (const name of names) {
		if (ignored.includes(name)) continue;
		if (!sameValue(initial[name], current[name])) return true;
	}
	return false;
}
