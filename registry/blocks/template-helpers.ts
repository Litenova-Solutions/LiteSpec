// Shared helpers of the page templates (ListPage and the ten others). Every
// template draws one of the same state tokens, reads one command shape, and
// chooses its filter control and column priority by the same rules.

import type { DataTableColumnKind, DataTableColumnPriority } from './table-helpers.js';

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
