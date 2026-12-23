// Pure helpers of the ReportTree item: a hierarchy of report rows with exact subtotals.
// Rows arrive flat, and each row names its parent. Money stays exact decimal text and is summed with sumDecimalText.

import type { Money } from './value-format.js';
import type { DataTableColumnKind, DecimalText } from './table-helpers.js';
import { isSummableColumnKind, sumDecimalText } from './table-helpers.js';

/** One row of the tree. Cells hold the text of each column by column id; a money cell is exact decimal text. A row without children is a leaf. */
export interface TreeRow {
	id: string;
	parentId: string | null;
	cells: Record<string, string | null>;
	/** Address of the drill link of a leaf row. Draws an anchor. */
	drillHref?: string | undefined;
}

/** One column of the tree. The first column holds the row label. A money column names the currency its cells are in. */
export interface ReportTreeColumn {
	id: string;
	header: string;
	kind: DataTableColumnKind;
	/** ISO 4217 code of a money column. Required for money; other kinds draw no currency. */
	currency?: string | undefined;
}

/** One row as it draws: its depth from the top, whether it has children, and whether its children show. */
export interface VisibleTreeRow {
	row: TreeRow;
	depth: number;
	hasChildren: boolean;
	expanded: boolean;
}

function childrenByParent(rows: readonly TreeRow[]): Map<string, TreeRow[]> {
	const children = new Map<string, TreeRow[]>();
	for (const row of rows) {
		if (row.parentId === null) continue;
		const siblings = children.get(row.parentId);
		if (siblings === undefined) {
			children.set(row.parentId, [row]);
		} else {
			siblings.push(row);
		}
	}
	return children;
}

function requireRow(rows: readonly TreeRow[], id: string): TreeRow {
	const row = rows.find((candidate) => candidate.id === id);
	if (row === undefined) {
		throw new RangeError(`No row has the id ${id}`);
	}
	return row;
}

/**
 * Checks that the rows form a forest: every id is unique, every parent exists, and no row is its own ancestor.
 * @param rows the flat rows, in sibling order.
 * @throws RangeError naming the row for a duplicate id, a missing parent or a cycle.
 */
export function validateTree(rows: readonly TreeRow[]): void {
	const byId = new Map<string, TreeRow>();
	for (const row of rows) {
		if (byId.has(row.id)) {
			throw new RangeError(`Row ${row.id} has a duplicate id`);
		}
		byId.set(row.id, row);
	}
	for (const row of rows) {
		if (row.parentId !== null && !byId.has(row.parentId)) {
			throw new RangeError(`Row ${row.id} names the missing parent ${row.parentId}`);
		}
	}
	for (const row of rows) {
		const seen = new Set<string>();
		let current = row;
		for (;;) {
			if (seen.has(current.id)) {
				throw new RangeError(`Row ${row.id} sits in a cycle`);
			}
			seen.add(current.id);
			if (current.parentId === null) break;
			const parent = byId.get(current.parentId);
			if (parent === undefined) break;
			current = parent;
		}
	}
}

/**
 * The rows that draw, depth first, each parent followed by its children when it is expanded. Siblings keep the order of the input.
 * @param rows the flat rows, in sibling order. Validated first.
 * @param expanded the ids of the parents whose children show. Roots always show.
 * @returns the drawn rows in order.
 * @throws RangeError when the rows are not a forest.
 */
export function visibleRows(rows: readonly TreeRow[], expanded: ReadonlySet<string>): VisibleTreeRow[] {
	validateTree(rows);
	const children = childrenByParent(rows);
	const drawn: VisibleTreeRow[] = [];
	const visit = (row: TreeRow, depth: number): void => {
		const kids = children.get(row.id) ?? [];
		const open = kids.length > 0 && expanded.has(row.id);
		drawn.push({ row, depth, hasChildren: kids.length > 0, expanded: open });
		if (open) {
			for (const kid of kids) visit(kid, depth + 1);
		}
	};
	for (const row of rows) {
		if (row.parentId === null) visit(row, 0);
	}
	return drawn;
}

/**
 * The exact subtotal of a row in one column: the sum of the leaf rows under it, or the row's own value when it is a leaf. Missing values are skipped.
 * @param rows the flat rows.
 * @param id the id of the row.
 * @param column the column. Only money and quantity columns have a subtotal.
 * @returns the exact decimal total, or null for a column that is not summable or a row with no value under it.
 * @throws RangeError for an unknown row id or a value that is not exact decimal text.
 */
export function subtotalOf(rows: readonly TreeRow[], id: string, column: ReportTreeColumn): DecimalText | null {
	const start = requireRow(rows, id);
	if (!isSummableColumnKind(column.kind)) return null;
	const children = childrenByParent(rows);
	const values: DecimalText[] = [];
	const collect = (row: TreeRow): void => {
		const kids = children.get(row.id);
		if (kids === undefined || kids.length === 0) {
			const value = row.cells[column.id] ?? null;
			if (value !== null) values.push(value);
			return;
		}
		for (const kid of kids) collect(kid);
	};
	collect(start);
	return values.length === 0 ? null : sumDecimalText(values);
}

/**
 * The exact total of a column over the whole tree: the sum of the subtotals of the root rows.
 * @param rows the flat rows.
 * @param column the column. Only money and quantity columns have a total.
 * @returns the exact decimal total, or null when the column is not summable or no root holds a value.
 */
export function footTotal(rows: readonly TreeRow[], column: ReportTreeColumn): DecimalText | null {
	if (!isSummableColumnKind(column.kind)) return null;
	const totals: DecimalText[] = [];
	for (const row of rows) {
		if (row.parentId !== null) continue;
		const total = subtotalOf(rows, row.id, column);
		if (total !== null) totals.push(total);
	}
	return totals.length === 0 ? null : sumDecimalText(totals);
}

/**
 * The money of a cell, with the currency of its column.
 * @param column the money column.
 * @param amount the exact decimal text of the cell, or null for no amount.
 * @returns the money, or null for no amount.
 * @throws RangeError for a money column that names no currency.
 */
export function moneyOf(column: ReportTreeColumn, amount: DecimalText | null): Money | null {
	if (amount === null) return null;
	if (column.currency === undefined) {
		throw new RangeError(`Money column ${column.id} names no currency`);
	}
	return { amount, currency: column.currency };
}

/**
 * Toggles one row in the set of expanded parents.
 * @param expanded the current set. It is not changed.
 * @param id the parent to open or close.
 * @returns a new set with the id added when it was closed, and removed when it was open.
 */
export function toggleExpanded(expanded: ReadonlySet<string>, id: string): Set<string> {
	const next = new Set(expanded);
	if (next.has(id)) {
		next.delete(id);
	} else {
		next.add(id);
	}
	return next;
}

/**
 * The set that opens every parent.
 * @param rows the flat rows.
 * @returns the ids of the rows that have children.
 */
export function expandAll(rows: readonly TreeRow[]): Set<string> {
	return new Set(childrenByParent(rows).keys());
}

/**
 * The set that closes every parent.
 * @returns an empty set: only the roots show.
 */
export function collapseAll(): Set<string> {
	return new Set();
}
