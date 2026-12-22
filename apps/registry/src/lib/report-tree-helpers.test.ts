import { describe, expect, it } from 'vitest';
import {
	collapseAll,
	expandAll,
	footTotal,
	moneyOf,
	subtotalOf,
	toggleExpanded,
	validateTree,
	visibleRows,
	type ReportTreeColumn,
	type TreeRow
} from '#blocks/report-tree-helpers.js';

// Expected values come from the contract: the rows are a forest, subtotals are exact decimal sums of the leaves,
// and a missing value is never a zero total. Nothing here is computed by the code under test.

const cells = (line: string, amount: string | null = null): Record<string, string | null> => ({
	line,
	amount
});

const root = (id: string, line: string): TreeRow => ({ id, parentId: null, cells: cells(line) });
const child = (id: string, parentId: string, line: string, amount: string | null = null): TreeRow => ({
	id,
	parentId,
	cells: cells(line, amount)
});

const amountColumn: ReportTreeColumn = { id: 'amount', header: 'Amount', kind: 'money', currency: 'EUR' };
const lineColumn: ReportTreeColumn = { id: 'line', header: 'Line', kind: 'text' };
const quantityColumn: ReportTreeColumn = { id: 'amount', header: 'Items', kind: 'quantity' };

// Travel has Flights (two expenses) and Meals has Coffee (0.10 and 0.20).
const report: TreeRow[] = [
	root('travel', 'Travel'),
	child('flights', 'travel', 'Flights'),
	child('flight', 'flights', 'Flight to Lisbon', '186.40'),
	child('transfer', 'flights', 'Airport transfer', '24.50'),
	root('meals', 'Meals'),
	child('coffee', 'meals', 'Coffee'),
	child('station', 'coffee', 'Coffee at the station', '0.10'),
	child('client', 'coffee', 'Coffee with the client', '0.20')
];

describe('validateTree', () => {
	it('accepts a forest of roots and children (positive)', () => {
		expect(() => validateTree(report)).not.toThrow();
	});

	it('accepts no rows at all (boundary)', () => {
		expect(() => validateTree([])).not.toThrow();
	});

	it('names the row with a duplicate id (negative)', () => {
		expect(() => validateTree([root('a', 'A'), root('a', 'again')])).toThrow(RangeError);
		expect(() => validateTree([root('a', 'A'), root('a', 'again')])).toThrow(/Row a has a duplicate id/);
	});

	it('names the row whose parent is missing (negative)', () => {
		expect(() => validateTree([child('x', 'nowhere', 'X')])).toThrow(/Row x names the missing parent nowhere/);
	});

	it('refuses a cycle, and names a row that only leads into it (negative)', () => {
		const cycle = [child('a', 'b', 'A'), child('b', 'a', 'B')];
		expect(() => validateTree(cycle)).toThrow(/sits in a cycle/);
		const leadsIn = [...cycle, child('c', 'a', 'C')];
		expect(() => validateTree(leadsIn)).toThrow(/Row (a|b|c) sits in a cycle/);
	});

	it('refuses a row that is its own parent (boundary)', () => {
		expect(() => validateTree([child('self', 'self', 'Self')])).toThrow(/sits in a cycle/);
	});
});

describe('visibleRows', () => {
	it('draws only the roots when nothing is expanded (positive)', () => {
		const drawn = visibleRows(report, new Set());
		expect(drawn.map((entry) => entry.row.id)).toEqual(['travel', 'meals']);
		expect(drawn.every((entry) => entry.depth === 0 && entry.hasChildren && !entry.expanded)).toBe(true);
	});

	it('draws the children of an expanded parent after it, in the given sibling order, with depth (positive)', () => {
		const drawn = visibleRows(report, new Set(['travel', 'flights']));
		expect(drawn.map((entry) => [entry.row.id, entry.depth])).toEqual([
			['travel', 0],
			['flights', 1],
			['flight', 2],
			['transfer', 2],
			['meals', 0]
		]);
	});

	it('keeps a collapsed child closed, so its grandchildren do not draw (negative)', () => {
		const drawn = visibleRows(report, new Set(['travel', 'meals']));
		expect(drawn.map((entry) => entry.row.id)).toEqual(['travel', 'flights', 'meals', 'coffee']);
		expect(drawn.find((entry) => entry.row.id === 'flights')?.expanded).toBe(false);
	});

	it('marks a leaf as not expanded even when its id is in the set (boundary)', () => {
		const leaf = visibleRows(report, new Set(['travel', 'flights', 'flight'])).find((entry) => entry.row.id === 'flight');
		expect(leaf).toEqual({ row: report[2], depth: 2, hasChildren: false, expanded: false });
	});

	it('draws nothing for no rows (boundary)', () => {
		expect(visibleRows([], new Set())).toEqual([]);
	});

	it('refuses cyclic rows rather than dropping them (negative)', () => {
		expect(() => visibleRows([child('a', 'b', 'A'), child('b', 'a', 'B')], new Set())).toThrow(RangeError);
	});
});

describe('subtotalOf', () => {
	it('sums the leaves exactly, so 0.10 and 0.20 total 0.30 (positive)', () => {
		expect(subtotalOf(report, 'coffee', amountColumn)).toBe('0.30');
		expect(subtotalOf(report, 'meals', amountColumn)).toBe('0.30');
	});

	it('sums a parent of two expenses with the exact fraction of the column (positive)', () => {
		expect(subtotalOf(report, 'flights', amountColumn)).toBe('210.90');
		expect(subtotalOf(report, 'travel', amountColumn)).toBe('210.90');
	});

	it('returns the own value of a leaf (boundary)', () => {
		expect(subtotalOf(report, 'flight', amountColumn)).toBe('186.40');
	});

	it('returns null for a parent with no values under it (boundary)', () => {
		const empty = [root('a', 'A'), child('b', 'a', 'B')];
		expect(subtotalOf(empty, 'a', amountColumn)).toBeNull();
	});

	it('returns null for a column kind that is not summable (negative)', () => {
		expect(subtotalOf(report, 'travel', lineColumn)).toBeNull();
	});

	it('throws for an unknown row id (negative)', () => {
		expect(() => subtotalOf(report, 'unknown', amountColumn)).toThrow(RangeError);
	});

	it('throws for a value that is not exact decimal text, rather than summing it (negative)', () => {
		const floaty = [root('a', 'A'), child('b', 'a', 'B', '1e2')];
		expect(() => subtotalOf(floaty, 'a', amountColumn)).toThrow(RangeError);
	});
});

describe('footTotal', () => {
	it('sums the root subtotals exactly (positive)', () => {
		expect(footTotal(report, amountColumn)).toBe('211.20');
	});

	it('returns null for a column that is not summable (negative)', () => {
		expect(footTotal(report, lineColumn)).toBeNull();
	});

	it('returns null when no root holds a value, so a missing total is never zero (boundary)', () => {
		expect(footTotal([root('a', 'A')], amountColumn)).toBeNull();
		expect(footTotal([], amountColumn)).toBeNull();
	});

	it('sums a quantity column as well as money (boundary)', () => {
		const items = [
			{ id: 'a', parentId: null, cells: { amount: null, line: 'A' } },
			{ id: 'b', parentId: 'a', cells: { amount: '2', line: 'B' } },
			{ id: 'c', parentId: 'a', cells: { amount: '3', line: 'C' } }
		];
		expect(footTotal(items, quantityColumn)).toBe('5');
	});
});

describe('toggleExpanded, expandAll and collapseAll', () => {
	it('opens a closed parent and closes an open one, without changing the set it is given (positive)', () => {
		const start = new Set(['travel']);
		const opened = toggleExpanded(start, 'meals');
		expect([...opened].sort()).toEqual(['meals', 'travel']);
		expect([...start]).toEqual(['travel']);
		expect([...toggleExpanded(opened, 'travel')]).toEqual(['meals']);
	});

	it('toggled twice returns to the same set (boundary)', () => {
		const once = toggleExpanded(new Set(), 'travel');
		expect([...toggleExpanded(once, 'travel')]).toEqual([]);
	});

	it('expandAll names only the rows that have children (positive)', () => {
		expect([...expandAll(report)].sort()).toEqual(['coffee', 'flights', 'meals', 'travel']);
	});

	it('expandAll of no rows is empty (boundary)', () => {
		expect(expandAll([]).size).toBe(0);
	});

	it('collapseAll is empty, so only the roots show (positive)', () => {
		expect(collapseAll().size).toBe(0);
		expect(visibleRows(report, collapseAll()).map((entry) => entry.row.id)).toEqual(['travel', 'meals']);
	});
});

describe('moneyOf', () => {
	it('pairs the amount with the column currency (positive)', () => {
		expect(moneyOf(amountColumn, '0.30')).toEqual({ amount: '0.30', currency: 'EUR' });
	});

	it('returns null for no amount, so a missing amount is never zero (boundary)', () => {
		expect(moneyOf(amountColumn, null)).toBeNull();
	});

	it('refuses a money column that names no currency (negative)', () => {
		const noCurrency: ReportTreeColumn = { id: 'amount', header: 'Amount', kind: 'money' };
		expect(() => moneyOf(noCurrency, '1.00')).toThrow(/names no currency/);
	});
});
