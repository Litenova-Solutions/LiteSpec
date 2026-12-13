<script lang="ts">
	import ReportPage, { type ReportContract, type ReportPageLabels, type ReportRow } from '#blocks/ReportPage.svelte';
	import type { TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { SEED_CURRENCY, SEED_EXPENSES } from './seed.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

	// The seed holds each day as "3 Nov 2026". A reimbursement is posted at ten in the morning, UTC+01:00.
	function postedAt(day: string): string {
		const [dayOfMonth = '1', month = 'Jan', year = '2026'] = day.split(' ');
		const monthNumber = String(MONTHS.indexOf(month) + 1).padStart(2, '0');
		return `${year}-${monthNumber}-${dayOfMonth.padStart(2, '0')}T10:00:00+01:00`;
	}

	// The reimbursed expenses are the approved seed expenses. The record keeps the amount as a
	// decimal and the currency as text, so the amount is a quantity column beside its currency.
	// The report lists them newest first.
	const rows: ReportRow[] = SEED_EXPENSES.filter((expense) => expense.status === 'Approved')
		.map((expense, index) => ({
			expenseId: expense.id,
			employeeId: `emp-${String(10 + index)}`,
			amount: expense.amount,
			currency: SEED_CURRENCY,
			reimbursedAt: postedAt(expense.date)
		}))
		.reverse();

	const contract: ReportContract = {
		report: {
			parameters: [],
			columns: [
				{ name: 'expenseId', kind: 'id' },
				{ name: 'employeeId', kind: 'id' },
				{ name: 'amount', kind: 'quantity' },
				{ name: 'currency', kind: 'text' },
				{ name: 'reimbursedAt', kind: 'date-time' }
			],
			exports: []
		}
	};

	const labels: ReportPageLabels = {
		title: 'Reimbursed expenses',
		description: 'Expenses paid out, with the employee each one was paid to.',
		columns: {
			expenseId: 'Expense',
			employeeId: 'Employee',
			amount: 'Amount',
			currency: 'Currency',
			reimbursedAt: 'Reimbursed'
		},
		fields: {},
		apply: 'Apply',
		applied: () => 'All reimbursed expenses, newest first.',
		resultsTitle: 'Reimbursed expenses',
		totals: 'Total',
		zone: (zone) => `Times in ${zone}`,
		exports: {},
		states: {
			empty: {
				title: 'No expenses were reimbursed',
				description: 'Reimbursed expenses appear here once the payout batch has run.'
			},
			error: {
				title: 'The report could not be loaded',
				description: 'Reload the page to try again.'
			}
		}
	};

	const exportLinks: TemplateCommand[] = [
		{ id: 'use-case/spending.export-expenses', label: 'Export expenses', href: '#export-expenses' }
	];

	// The empty and error states have no rows; the ready state reads the seed.
	const drawn = $derived<TemplateState>(stateProp);
	const shownRows = $derived<readonly ReportRow[]>(drawn === 'empty' || drawn === 'error' ? [] : rows);
</script>

<ReportPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
	{labels}
	rows={shownRows}
	state={drawn}
	{exportLinks}
	onApply={() => undefined}
/>
