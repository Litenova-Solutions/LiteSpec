// Shared helpers of the page templates (ListPage and the ten others). Every
// template draws one of the same state tokens, reads one command shape, and
// chooses its filter control and column priority by the same rules.

import type { DataTableColumnKind, DataTableColumnPriority } from './table-helpers.js';
import type { Money, TemplateValue } from './value-format.js';
import { formatMoney } from './value-format.js';

/** The state tokens a template draws, as the screen record names them, plus ready. */
export const templateStates = [
	'ready',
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
 * @returns primary for the row name, money and status; secondary for other text, quantity and dates; optional for ids.
 */
export function listColumnPriorityOf(kind: DataTableColumnKind, firstText: boolean): DataTableColumnPriority {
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

/** The value of one form field: text, a choice or a checkbox, exact money, or the values of several choices. */
export type FormValue = TemplateValue | string[];

/** The draft of a form, by field name. A nested field of an object is keyed by its path, such as address.city. */
export type FormValues = Record<string, FormValue>;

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
 * The id of the control a field draws. The error summary links to it, and a choice group's first input carries it.
 * @param name the field name, or the path of a nested field.
 * @returns the element id.
 */
export function fieldAnchorOf(name: string): string {
	return `field-${name}`;
}

/** The sentences a form states for a missing value and a value of the wrong shape. */
export interface FieldMessages {
	required: (label: string) => string;
	invalid: (label: string) => string;
}

/**
 * Whether a value holds nothing. A checkbox value is never empty; a money value is empty when either part is.
 * @param value the value of a field, or undefined when the draft has none.
 * @returns true for no value, a blank text, an empty list, or money missing its amount or currency.
 */
export function isEmptyValue(value: FormValue | undefined): boolean {
	if (value === undefined || value === null) return true;
	if (typeof value === 'string') return value.trim() === '';
	if (typeof value === 'boolean') return false;
	if (Array.isArray(value)) return value.length === 0;
	return value.amount.trim() === '' || value.currency.trim() === '';
}

function isMoney(value: FormValue | undefined): value is Money {
	return typeof value === 'object' && value !== null && !Array.isArray(value);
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
 * Whether a filled value has the shape its kind states. An empty value is not checked here; the required rule checks it.
 * @param field the form field.
 * @param value the value of the field.
 * @returns true when the value is well formed for the kind: a whole number for integer, a decimal for decimal, an address for email, exact money for money.
 */
export function isWellFormed(field: FormField, value: FormValue | undefined): boolean {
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
		default:
			return true;
	}
}

/**
 * The messages of the fields that fail validation, checked on submit in record order.
 * Object and list fields are not checked here; their nested inputs are a recorded gap.
 * @param fields the form fields in record order.
 * @param values the draft.
 * @param labelOf the label of a field, by name.
 * @param messages the required and invalid sentences.
 * @returns the message of each failing field, by name. Empty when the draft passes.
 */
export function validationErrorsOf(
	fields: readonly FormField[],
	values: FormValues,
	labelOf: (name: string) => string,
	messages: FieldMessages,
): Record<string, string> {
	const errors: Record<string, string> = {};
	for (const field of fields) {
		if (field.kind === 'object' || field.kind === 'list') continue;
		const value = values[field.name];
		const missing = field.kind === 'boolean' ? value !== true : isEmptyValue(value);
		if (field.required && missing) errors[field.name] = messages.required(labelOf(field.name));
		else if (!isWellFormed(field, value)) errors[field.name] = messages.invalid(labelOf(field.name));
	}
	return errors;
}

/** One entry of the error summary. A field of null names no field; its text stands alone. */
export interface FormErrorItem {
	field: string | null;
	text: string;
}

/**
 * The entries of the error summary, each message once. The refusal replaces the route's error for its field.
 * @param fields the form fields in record order.
 * @param errors the messages by field name.
 * @param refusal the refusal sentence, with the field the rule governs when it names one.
 * @returns the entries in record order, then the messages that name no field.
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
	for (const field of fields) {
		const text = texts[field.name];
		if (text === undefined) continue;
		items.push({ field: field.name, text });
		placed.add(field.name);
	}
	for (const [name, text] of Object.entries(texts)) {
		if (!placed.has(name)) items.push({ field: null, text });
	}
	if (refusal !== undefined && refusal.field === undefined) items.push({ field: null, text: refusal.text });
	return items;
}

function sameValue(a: FormValue | undefined, b: FormValue | undefined): boolean {
	if (Array.isArray(a) || Array.isArray(b)) {
		return Array.isArray(a) && Array.isArray(b) && a.length === b.length && a.every((item, index) => item === b[index]);
	}
	if (isMoney(a) && isMoney(b)) return a.amount === b.amount && a.currency === b.currency;
	return (a ?? null) === (b ?? null);
}

/**
 * Whether the draft differs from its first value. The unsaved-changes guard reads it.
 * @param initial the draft when the form was first drawn.
 * @param current the draft now.
 * @returns true when any field holds a different value.
 */
export function draftChanged(initial: FormValues, current: FormValues): boolean {
	const names = new Set([...Object.keys(initial), ...Object.keys(current)]);
	for (const name of names) {
		if (!sameValue(initial[name], current[name])) return true;
	}
	return false;
}
