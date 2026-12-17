<script lang="ts">
	import ListPage, { type ListContract, type ListPageLabels, type ListRow } from '#blocks/ListPage.svelte';
	import type { TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { SEED_CURRENCY, SEED_EXPENSES } from './seed.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	const PAGE_SIZE = 5;
	const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

	// The seed holds each day as "3 Nov 2026". Each expense is submitted at nine in the morning, UTC+01:00.
	function submittedAt(day: string): string {
		const [dayOfMonth = '1', month = 'Jan', year = '2026'] = day.split(' ');
		const monthNumber = String(MONTHS.indexOf(month) + 1).padStart(2, '0');
		return `${year}-${monthNumber}-${dayOfMonth.padStart(2, '0')}T09:00:00+01:00`;
	}

	const rows: ListRow[] = SEED_EXPENSES.map((expense) => ({
		reference: expense.id,
		title: expense.title,
		amount: { amount: expense.amount, currency: SEED_CURRENCY },
		status: expense.status.toLowerCase(),
		submittedAt: submittedAt(expense.date)
	}));

	const contract: ListContract = {
		columns: [
			{ name: 'reference', kind: 'id' },
			{ name: 'title', kind: 'text' },
			{ name: 'amount', kind: 'money' },
			{ name: 'status', kind: 'status' },
			{ name: 'submittedAt', kind: 'date-time' }
		],
		list: {
			filters: [{ name: 'status', choices: ['draft', 'submitted', 'approved', 'returned'] }],
			identity: 'reference',
			defaultLimit: PAGE_SIZE
		}
	};

	const labels: ListPageLabels = {
		title: 'Expenses',
		description: 'Expenses you claimed, with their state.',
		columns: {
			reference: 'Reference',
			title: 'Expense',
			amount: `Amount (${SEED_CURRENCY})`,
			status: 'Status',
			submittedAt: 'Submitted'
		},
		filters: { status: 'Status' },
		choices: {
			status: { draft: 'Draft', submitted: 'Submitted', approved: 'Approved', returned: 'Returned' }
		},
		tones: {
			status: { draft: 'neutral', submitted: 'info', approved: 'positive', returned: 'caution' }
		},
		all: 'All',
		count: (total) => `${total} expenses`,
		zone: (zone) => `Times in ${zone}`,
		states: {
			'first-use': {
				title: 'No expenses yet',
				description: 'Expenses you claim this month appear here once you add them.'
			},
			'no-results': {
				title: 'No expenses match this status',
				description: 'Choose another status to see other expenses.'
			},
			error: {
				title: 'The expenses could not be loaded',
				description: 'Reload the page to try again.'
			},
			forbidden: {
				title: 'Not available',
				description: 'You cannot see the expenses of this account.'
			}
		}
	};

	const commands: TemplateCommand[] = [{ id: 'new-expense', label: 'New expense', href: '#new-expense', primary: true }];

	let applied = $state<Record<string, string | null>>({});
	let pageIndex = $state(0);

	// The first-use and error states have no rows; the other states read the seed.
	const source = $derived<readonly ListRow[]>(stateProp === 'first-use' || stateProp === 'error' ? [] : rows);
	const matching = $derived(source.filter((row) => !applied.status || row.status === applied.status));
	const pageRows = $derived(matching.slice(pageIndex * PAGE_SIZE, (pageIndex + 1) * PAGE_SIZE));
	const drawn = $derived<TemplateState>(
		stateProp === 'ready' && matching.length === 0 ? (applied.status ? 'no-results' : 'first-use') : stateProp
	);

	function setFilter(name: string, value: string | null): void {
		applied = { ...applied, [name]: value };
		pageIndex = 0;
	}
</script>

<ListPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
	{labels}
	rows={pageRows}
	total={matching.length}
	{pageIndex}
	appliedFilters={applied}
	state={drawn}
	{commands}
	onFilter={setFilter}
	onPage={(next) => (pageIndex = next)}
	rowHref={(row) => `#${String(row.reference)}`}
/>
