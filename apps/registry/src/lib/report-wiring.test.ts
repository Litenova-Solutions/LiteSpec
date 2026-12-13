import { describe, expect, it } from 'vitest';
import {
	initialPickerOf,
	periodFromValues,
	presetOf,
	treeOf,
	type ReportPeriod,
	type ReportRow,
	type ReportTreeConfig
} from '#blocks/report-page-helpers.js';
import type { ReportTreeColumn } from '#blocks/ReportTree.svelte';

// The expected values come from the tree and calendar rules the report states: a row names one
// parent or none, every parent exists, no row is its own ancestor, and a calendar period starts and ends on the
// days a calendar gives. None of them is read from the code under test.

const columns: ReportTreeColumn[] = [
	{ id: 'label', header: 'Category', kind: 'text' },
	{ id: 'lines', header: 'Expenses', kind: 'quantity' },
	{ id: 'amount', header: 'Amount', kind: 'money', currency: 'USD' }
];

const config: ReportTreeConfig = {
	parentKey: 'parentId',
	labelColumn: 'label',
	idKey: 'rowId',
	currency: 'USD',
	labels: {
		caption: 'Spend',
		expand: (label) => `Expand ${label}`,
		collapse: (label) => `Collapse ${label}`,
		drill: (label) => `Open ${label}`,
		drillText: 'Open',
		actions: 'Actions',
		expandAll: 'Expand all',
		collapseAll: 'Collapse all',
		total: 'Total',
		noAmount: 'No amount',
		loading: 'Loading',
		empty: 'Empty',
		error: 'Error'
	}
};

function row(rowId: string, parentId: string | null, label: string, lines: string, amount: string | null): ReportRow {
	return {
		rowId,
		parentId,
		label,
		lines,
		amount: amount === null ? null : { amount, currency: 'USD' }
	};
}

describe('treeOf', () => {
	it('converts a forest of rows and keeps every root as a null parent', () => {
		const rows = [
			row('meals', null, 'Meals', '1', '84.20'),
			row('exp-001', 'meals', 'Client lunch', '1', '84.20'),
			row('training', null, 'Training', '1', '650.00')
		];
		const result = treeOf(rows, config, columns);
		expect(result.fault).toBeNull();
		expect(result.rows.map((entry) => entry.id)).toEqual(['meals', 'exp-001', 'training']);
		expect(result.rows[0]?.parentId).toBeNull();
		expect(result.rows[1]?.parentId).toBe('meals');
		expect(result.rows[1]?.cells).toEqual({ label: 'Client lunch', lines: '1', amount: '84.20' });
	});

	it('draws no cell text for a money cell that holds no amount', () => {
		const result = treeOf([row('meals', null, 'Meals', '0', null)], config, columns);
		expect(result.fault).toBeNull();
		expect(result.rows[0]?.cells.amount).toBeNull();
	});

	it('reports a row whose parent is missing, naming the parent', () => {
		const result = treeOf([row('exp-001', 'meals', 'Client lunch', '1', '84.20')], config, columns);
		expect(result.rows).toEqual([]);
		expect(result.fault).toContain('missing parent meals');
	});

	it('reports a duplicate id', () => {
		const result = treeOf([row('meals', null, 'Meals', '1', '1.00'), row('meals', null, 'Again', '1', '1.00')], config, columns);
		expect(result.fault).toContain('duplicate id');
	});

	it('reports a cycle of parents', () => {
		const result = treeOf([row('a', 'b', 'A', '1', '1.00'), row('b', 'a', 'B', '1', '1.00')], config, columns);
		expect(result.fault).toContain('cycle');
	});

	it('reports a row with no id instead of drawing it under an empty id', () => {
		const withoutId: ReportRow = { parentId: null, label: 'Nameless', lines: '1', amount: null };
		const result = treeOf([withoutId], config, columns);
		expect(result.fault).toBe('A row has no rowId');
	});

	it('accepts no rows as an empty tree', () => {
		expect(treeOf([], config, columns)).toEqual({ rows: [], fault: null });
	});
});

describe('periodFromValues', () => {
	it('reads a period whose first and last day are calendar days', () => {
		expect(periodFromValues({ from: '2026-11-01', to: '2026-11-30' }, 'from', 'to')).toEqual({
			from: '2026-11-01',
			to: '2026-11-30'
		});
	});

	it('accepts a period of one day, where the first and last day are the same', () => {
		expect(periodFromValues({ from: '2026-11-15', to: '2026-11-15' }, 'from', 'to')).toEqual({
			from: '2026-11-15',
			to: '2026-11-15'
		});
	});

	it('refuses a period that ends before it starts', () => {
		expect(periodFromValues({ from: '2026-11-30', to: '2026-11-01' }, 'from', 'to')).toBeNull();
	});

	it('refuses a day that is not a real calendar day', () => {
		expect(periodFromValues({ from: '2026-02-30', to: '2026-03-01' }, 'from', 'to')).toBeNull();
	});

	it('refuses a field that is missing or not text', () => {
		expect(periodFromValues({ from: '2026-11-01' }, 'from', 'to')).toBeNull();
		expect(periodFromValues({ from: '2026-11-01', to: true }, 'from', 'to')).toBeNull();
	});
});

describe('presetOf', () => {
	it('names the calendar month that holds the anchor', () => {
		expect(presetOf({ from: '2026-11-01', to: '2026-11-30' }, '2026-11-15', 1)).toBe('month');
	});

	it('names the calendar year, and the fiscal year when it starts in another month', () => {
		expect(presetOf({ from: '2026-01-01', to: '2026-12-31' }, '2026-11-15', 1)).toBe('year');
		expect(presetOf({ from: '2026-04-01', to: '2027-03-31' }, '2026-11-15', 4)).toBe('fiscal-year');
	});

	it('names a period that is no calendar period as custom', () => {
		expect(presetOf({ from: '2026-11-02', to: '2026-11-20' }, '2026-11-15', 1)).toBe('custom');
	});
});

describe('initialPickerOf', () => {
	const period: ReportPeriod = {
		fromField: 'from',
		toField: 'to',
		anchor: '2026-11-15',
		comparison: true,
		labels: {
			legend: 'Period',
			presets: { month: 'Month', quarter: 'Quarter', 'fiscal-year': 'Fiscal year', year: 'Year', custom: 'Custom' },
			previous: 'Back',
			next: 'Forward',
			periodText: (value) => value.from,
			comparison: 'Compare',
			comparisons: { none: 'None', 'previous-period': 'Previous', 'same-period-last-year': 'Last year' },
			comparisonText: (value) => value.from,
			custom: {
				label: 'Custom',
				startLabel: 'Start',
				endLabel: 'End',
				calendarLabel: 'Calendar',
				clearLabel: 'Clear',
				rangeErrorLabel: 'Range',
				invalidLabel: 'Invalid',
				applyLabel: 'Apply',
				cancelLabel: 'Cancel'
			}
		}
	};

	it('starts on the calendar month around the anchor when the route gives no days', () => {
		expect(initialPickerOf({}, period)).toEqual({
			period: { from: '2026-11-01', to: '2026-11-30' },
			preset: 'month',
			comparison: null
		});
	});

	it('starts on the days the route gives, with the preset that names them', () => {
		expect(initialPickerOf({ from: '2026-01-01', to: '2026-12-31' }, period)).toEqual({
			period: { from: '2026-01-01', to: '2026-12-31' },
			preset: 'year',
			comparison: null
		});
	});

	it('ignores days that are not a period and starts on the month around the anchor', () => {
		expect(initialPickerOf({ from: '2026-12-31', to: '2026-01-01' }, period).period).toEqual({
			from: '2026-11-01',
			to: '2026-11-30'
		});
	});
});
