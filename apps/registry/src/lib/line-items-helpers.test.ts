import { describe, expect, it } from 'vitest';
import {
	addRow,
	balanceOf,
	lineIdKey,
	lineTotal,
	moveRow,
	removeRow,
	restoreRow,
	validateRows,
	withLineIds,
	type LineItem,
	type LineItemColumn
} from '#blocks/line-items-helpers.js';

// Expected values come from the contract: exact decimal arithmetic, the ISO 4217 minor units (USD 2, JPY 0, KWD 3),
// and the separators of the locale (nl-NL: comma decimal). Nothing is rounded, and no sum is taken as floating point.

const withId = (id: string, cells: Record<string, string>): LineItem => ({ [lineIdKey]: id, ...cells });

const journalColumns: LineItemColumn[] = [
	{ name: 'account', kind: 'text', required: true },
	{ name: 'debit', kind: 'money' },
	{ name: 'credit', kind: 'money' }
];

describe('lineTotal', () => {
	it('sums exact decimal text, so 0.10 and 0.20 total 0.30 (positive)', () => {
		const rows = [withId('a', { amount: '0.10' }), withId('b', { amount: '0.20' })];
		expect(lineTotal(rows, 'amount', 'USD')).toEqual({ total: '0.30', skipped: 0 });
	});

	it('counts a cell that does not parse as skipped and leaves it out of the total (negative)', () => {
		const rows = [withId('a', { amount: '1.00' }), withId('b', { amount: 'abc' }), withId('c', { amount: '' }), withId('d', { amount: '2.50' })];
		expect(lineTotal(rows, 'amount', 'USD')).toEqual({ total: '3.50', skipped: 2 });
	});

	it('totals to zero for no lines (boundary)', () => {
		expect(lineTotal([], 'amount', 'USD')).toEqual({ total: '0', skipped: 0 });
	});

	it('uses the zero decimals of JPY and refuses a decimal in it (boundary)', () => {
		const rows = [withId('a', { amount: '1200' }), withId('b', { amount: '300' }), withId('c', { amount: '12.5' })];
		expect(lineTotal(rows, 'amount', 'JPY')).toEqual({ total: '1500', skipped: 1 });
	});

	it('keeps the three decimals of KWD exact (boundary)', () => {
		const rows = [withId('a', { amount: '1.234' }), withId('b', { amount: '0.001' })];
		expect(lineTotal(rows, 'amount', 'KWD')).toEqual({ total: '1.235', skipped: 0 });
	});

	it('keeps a 30-digit amount exact (boundary)', () => {
		const rows = [withId('a', { amount: '123456789012345678901234567890.12' }), withId('b', { amount: '0.88' })];
		expect(lineTotal(rows, 'amount', 'USD')).toEqual({ total: '123456789012345678901234567891.00', skipped: 0 });
	});

	it('reads the locale separators of a Dutch amount (positive)', () => {
		const rows = [withId('a', { amount: '12,50' })];
		expect(lineTotal(rows, 'amount', 'EUR', 'nl-NL')).toEqual({ total: '12.50', skipped: 0 });
	});

	it('sums a negative amount when negatives are allowed in a total (boundary)', () => {
		const rows = [withId('a', { amount: '10.00' }), withId('b', { amount: '-12.00' })];
		expect(lineTotal(rows, 'amount', 'USD')).toEqual({ total: '-2.00', skipped: 0 });
	});
});

describe('balanceOf', () => {
	it('shows the exact difference of two decimals that differ by one cent, not balanced (boundary)', () => {
		const rows = [withId('a', { debit: '1000000.01', credit: '' }), withId('b', { debit: '', credit: '1000000.00' })];
		const balance = balanceOf(rows, 'debit', 'credit', 'USD');
		expect(balance).toEqual({ debit: '1000000.01', credit: '1000000.00', difference: '0.01', balanced: false });
	});

	it('is balanced only at an exact zero difference, whatever the written form (positive)', () => {
		const rows = [withId('a', { debit: '5.00', credit: '' }), withId('b', { debit: '', credit: '5' })];
		expect(balanceOf(rows, 'debit', 'credit', 'USD')).toMatchObject({ difference: '0.00', balanced: true });
	});

	it('is out of balance with a negative difference when the credits are larger (negative)', () => {
		const rows = [withId('a', { debit: '2.00', credit: '' }), withId('b', { debit: '', credit: '4.50' })];
		expect(balanceOf(rows, 'debit', 'credit', 'USD')).toMatchObject({ difference: '-2.50', balanced: false });
	});

	it('pads a difference with a fraction to the currency decimals (boundary)', () => {
		const rows = [withId('a', { debit: '0.1', credit: '' })];
		expect(balanceOf(rows, 'debit', 'credit', 'USD')).toMatchObject({ difference: '0.10', balanced: false });
	});

	it('is balanced for no lines at all, with a zero difference (boundary)', () => {
		expect(balanceOf([], 'debit', 'credit', 'USD')).toEqual({ debit: '0', credit: '0', difference: '0', balanced: true });
	});

	it('keeps the zero decimals of JPY without padding (boundary)', () => {
		const rows = [withId('a', { debit: '1500', credit: '' }), withId('b', { debit: '', credit: '1000' })];
		expect(balanceOf(rows, 'debit', 'credit', 'JPY')).toMatchObject({ difference: '500', balanced: false });
	});
});

describe('validateRows', () => {
	it('returns no errors for valid lines (positive)', () => {
		const rows = [withId('a', { account: 'Travel', debit: '12.50', credit: '' })];
		expect(validateRows(rows, journalColumns, 'USD')).toEqual([]);
	});

	it('flags a required blank cell, and not a blank optional one (negative)', () => {
		const rows = [withId('a', { account: '', debit: '', credit: '' })];
		expect(validateRows(rows, journalColumns, 'USD')).toEqual([{ rowIndex: 0, column: 'account', code: 'required' }]);
	});

	it('flags letters in a money cell as invalid-amount and too many decimals as too-many-decimals (negative)', () => {
		const rows = [withId('a', { account: 'x', debit: 'abc', credit: '1.234' })];
		expect(validateRows(rows, journalColumns, 'USD')).toEqual([
			{ rowIndex: 0, column: 'debit', code: 'invalid-amount' },
			{ rowIndex: 0, column: 'credit', code: 'too-many-decimals' }
		]);
	});

	it('refuses a negative money cell with negative, and gives one error per cell (boundary)', () => {
		const rows = [withId('a', { account: 'x', debit: '-1.234', credit: '' })];
		expect(validateRows(rows, journalColumns, 'USD')).toEqual([{ rowIndex: 0, column: 'debit', code: 'negative' }]);
	});

	it('accepts a quantity of 1 and refuses 0, a decimal and a negative quantity (boundary)', () => {
		const columns: LineItemColumn[] = [{ name: 'quantity', kind: 'quantity' }];
		expect(validateRows([withId('a', { quantity: '1' })], columns, 'EUR')).toEqual([]);
		expect(validateRows([withId('a', { quantity: '0' })], columns, 'EUR')).toEqual([{ rowIndex: 0, column: 'quantity', code: 'invalid-quantity' }]);
		expect(validateRows([withId('a', { quantity: '1.5' })], columns, 'EUR')).toEqual([{ rowIndex: 0, column: 'quantity', code: 'invalid-quantity' }]);
		expect(validateRows([withId('a', { quantity: '-2' })], columns, 'EUR')).toEqual([{ rowIndex: 0, column: 'quantity', code: 'invalid-quantity' }]);
	});
});

describe('addRow', () => {
	it('adds an empty line with a fresh id and an empty cell per column (positive)', () => {
		const rows = addRow([withId('a', { account: 'Travel', debit: '1', credit: '' })], journalColumns);
		expect(rows).toHaveLength(2);
		expect(rows[1]?.account).toBe('');
		expect(rows[1]?.[lineIdKey]).not.toBe('a');
	});

	it('returns the same array at the maximum (boundary)', () => {
		const rows = [withId('a', { account: '', debit: '', credit: '' })];
		expect(addRow(rows, journalColumns, 1)).toBe(rows);
	});
});

describe('removeRow', () => {
	it('removes the line at the index (positive)', () => {
		const rows = [withId('a', {}), withId('b', {}), withId('c', {})];
		expect(removeRow(rows, 1).map((row) => row[lineIdKey])).toEqual(['a', 'c']);
	});

	it('returns the same array at the minimum (boundary)', () => {
		const rows = [withId('a', {})];
		expect(removeRow(rows, 0, 1)).toBe(rows);
	});

	it('returns the same array for an index out of range (negative)', () => {
		const rows = [withId('a', {})];
		expect(removeRow(rows, 1)).toBe(rows);
		expect(removeRow(rows, -1)).toBe(rows);
	});
});

describe('restoreRow and moveRow', () => {
	it('puts a removed line back at its index, which is what undo does (positive)', () => {
		const rows = [withId('a', {}), withId('b', {}), withId('c', {})];
		const removed = rows[1];
		if (removed === undefined) throw new Error('fixture');
		const after = removeRow(rows, 1);
		expect(restoreRow(after, removed, 1).map((row) => row[lineIdKey])).toEqual(['a', 'b', 'c']);
	});

	it('appends a restored line whose index is past the end, and skips one already present (boundary)', () => {
		const rows = [withId('a', {})];
		const extra = withId('z', {});
		expect(restoreRow(rows, extra, 9).map((row) => row[lineIdKey])).toEqual(['a', 'z']);
		expect(restoreRow(rows, rows[0] ?? extra, 0)).toBe(rows);
	});

	it('returns the same array for a move out of range or to the same index (negative)', () => {
		const rows = [withId('a', {}), withId('b', {})];
		expect(moveRow(rows, 0, 2)).toBe(rows);
		expect(moveRow(rows, 5, 0)).toBe(rows);
		expect(moveRow(rows, 1, 1)).toBe(rows);
	});

	it('moves a line and keeps every id stable (positive)', () => {
		const rows = [withId('a', {}), withId('b', {}), withId('c', {})];
		expect(moveRow(rows, 0, 2).map((row) => row[lineIdKey])).toEqual(['b', 'c', 'a']);
	});
});

describe('withLineIds', () => {
	it('gives an id to each line that has none and keeps the ids of the others (positive)', () => {
		const rows = withLineIds([{ account: 'Travel' }, withId('kept', { account: 'Meals' })]);
		expect(rows[0]?.[lineIdKey]).toMatch(/\S/);
		expect(rows[1]?.[lineIdKey]).toBe('kept');
	});

	it('returns the lines unchanged when every line has an id (boundary)', () => {
		const rows = [withId('a', {})];
		expect(withLineIds(rows)[0]).toBe(rows[0]);
	});
});
