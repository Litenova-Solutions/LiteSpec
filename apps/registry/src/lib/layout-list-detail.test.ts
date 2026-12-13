import { describe, expect, it } from 'vitest';
import {
	factsToShow,
	masterDetailPaneState,
	showsPager,
} from '#blocks/layout-list-detail-helpers.js';

describe('showsPager', () => {
	it('shows the pager when the rows fill more than one page', () => {
		expect(showsPager(12, 5)).toBe(true);
	});

	it('hides the pager when the rows fit on one page exactly', () => {
		expect(showsPager(5, 5)).toBe(false);
	});

	it('hides the pager when there are no rows', () => {
		expect(showsPager(0, 5)).toBe(false);
	});

	it('shows the pager as soon as one row spills onto a second page', () => {
		expect(showsPager(6, 5)).toBe(true);
	});

	it('refuses a page size below one', () => {
		expect(() => showsPager(12, 0)).toThrow(RangeError);
	});

	it('refuses a negative row count', () => {
		expect(() => showsPager(-1, 5)).toThrow(RangeError);
	});

	it('shows no pager for a list with no page size, however many rows it holds', () => {
		expect(showsPager(1000, null)).toBe(false);
	});

	it('still refuses a negative row count for a list with no page size', () => {
		expect(() => showsPager(-1, null)).toThrow(RangeError);
	});
});

describe('masterDetailPaneState', () => {
	it('draws no pane when the layout has no detail', () => {
		expect(masterDetailPaneState(false, false)).toBe('hidden');
	});

	it('draws no pane when the layout has no detail even with a selection', () => {
		expect(masterDetailPaneState(false, true)).toBe('hidden');
	});

	it('draws the empty pane when nothing is selected', () => {
		expect(masterDetailPaneState(true, false)).toBe('empty');
	});

	it('draws the selected pane, the only state with a footer', () => {
		expect(masterDetailPaneState(true, true)).toBe('selected');
	});
});

describe('factsToShow', () => {
	const facts = [
		{ name: 'expenseId', kind: 'id' },
		{ name: 'description', kind: 'text' },
		{ name: 'state', kind: 'text' },
	] as const;

	it('leaves out the fact the header shows as its title', () => {
		expect(factsToShow(facts, ['description', 'state']).map((fact) => fact.name)).toEqual([
			'expenseId',
		]);
	});

	it('keeps every fact when the header shows none of them', () => {
		expect(factsToShow(facts, []).map((fact) => fact.name)).toEqual([
			'expenseId',
			'description',
			'state',
		]);
	});

	it('keeps the facts in record order and ignores a header name the facts do not carry', () => {
		expect(factsToShow(facts, ['missing', 'expenseId']).map((fact) => fact.name)).toEqual([
			'description',
			'state',
		]);
	});

	it('returns no fact for an empty record', () => {
		expect(factsToShow([], ['description'])).toEqual([]);
	});
});
