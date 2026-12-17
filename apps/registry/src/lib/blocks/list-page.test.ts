import { describe, expect, it } from 'vitest';
import type {
	FilterFor,
	ListContract,
	ListPageLabelsFor,
	ListRow,
	RowFor,
} from '#blocks/ListPage.svelte';

const contract = {
	columns: [
		{ name: 'reference', kind: 'id' },
		{ name: 'title', kind: 'text' },
		{ name: 'amount', kind: 'money' }
	],
	list: {
		filters: [{ name: 'status', choices: ['draft', 'approved'] }],
		identity: 'reference',
		defaultLimit: 5
	}
} as const;

type ExpenseContract = typeof contract;

describe('RowFor', () => {
	it('carries exactly the column keys of its contract', () => {
		const row: RowFor<ExpenseContract> = {
			reference: 'EXP-1000',
			title: 'Train tickets to the regional office',
			amount: { amount: '57.00', currency: 'USD' }
		};
		expect(row.reference).toBe('EXP-1000');
		expect(Object.keys(row)).toEqual(['reference', 'title', 'amount']);
	});

	it('accepts a null value for a column with no value', () => {
		const row: RowFor<ExpenseContract> = { reference: 'EXP-1001', title: 'Printer paper', amount: null };
		expect(row.amount).toBeNull();
	});

	it('refuses a misspelled column key at compile time', () => {
		// @ts-expect-error refernce is not a column of the contract
		const row: RowFor<ExpenseContract> = { refernce: 'EXP-1002', title: 'Taxi from the airport', amount: null };
		expect(Object.values(row)).toContain('EXP-1002');
	});

	it('refuses a row that omits a column of the contract', () => {
		// @ts-expect-error title is a column of the contract and the row must carry it
		const row: RowFor<ExpenseContract> = { reference: 'EXP-1003', amount: null };
		expect(Object.keys(row)).toEqual(['reference', 'amount']);
	});

	it('stays compatible with ListRow when the contract is unparameterized', () => {
		const row: RowFor<ListContract> = { anything: 'EXP-1004', other: null };
		const listRow: ListRow = row;
		expect(listRow.anything).toBe('EXP-1004');
		const asListContract: ListContract = contract;
		expect(asListContract.list.identity).toBe('reference');
	});
});

describe('FilterFor', () => {
	it('carries exactly the filter names of its contract', () => {
		const key: FilterFor<ExpenseContract> = 'status';
		expect(key).toBe('status');
	});

	it('refuses a filter name the contract does not declare', () => {
		// @ts-expect-error state is not a filter of the contract
		const key: FilterFor<ExpenseContract> = 'state';
		expect(key).toBe('state');
	});
});

describe('ListPageLabelsFor', () => {
	it('carries exactly the column keys of its contract', () => {
		const labels: ListPageLabelsFor<ExpenseContract> = {
			title: 'Expenses',
			columns: { reference: 'Reference', title: 'Expense', amount: 'Amount' },
			filters: { status: 'Status' },
			choices: { status: { draft: 'Draft', approved: 'Approved' } },
			all: 'All',
			count: (total) => `${total} expenses`,
			zone: (zone) => `Times in ${zone}`,
			states: {}
		};
		expect(labels.columns.title).toBe('Expense');
	});

	it('refuses a misspelled column key in the column labels', () => {
		const labels: ListPageLabelsFor<ExpenseContract> = {
			title: 'Expenses',
			// @ts-expect-error titel is not a column of the contract
			columns: { reference: 'Reference', titel: 'Expense', amount: 'Amount' },
			filters: { status: 'Status' },
			choices: { status: { draft: 'Draft', approved: 'Approved' } },
			all: 'All',
			count: (total) => `${total} expenses`,
			zone: (zone) => `Times in ${zone}`,
			states: {}
		};
		expect(Object.values(labels.columns)).toContain('Expense');
	});
});
