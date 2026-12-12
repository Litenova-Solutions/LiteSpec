<script lang="ts">
	import PageFrame from '#blocks/PageFrame.svelte';
	import Stack from '#blocks/Stack.svelte';
	import Split from '#blocks/Split.svelte';
	import MetricStrip from '#blocks/MetricStrip.svelte';
	import DataTable from '#blocks/DataTable.svelte';
	import BreakdownList from '#blocks/BreakdownList.svelte';
	import EmptyState from '#blocks/EmptyState.svelte';
	import type { DataTableColumn } from '#blocks/table-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import {
		PREVIOUS_MONTH_TOTALS,
		SEED_CURRENCY,
		SEED_EXPENSES,
		categoryTotals,
		totalsOf,
		trendOf,
		type SeedExpense
	} from './seed.js';
	import type { GalleryState } from './gallery.js';

	let { state = 'ready' }: { state?: GalleryState } = $props();

	// The list is the only thing that empties or fails. The totals and the
	// breakdown come from the seed in every state except empty, where the
	// set has no rows and every figure is zero.
	const rows = $derived<readonly SeedExpense[]>(state === 'empty' ? [] : SEED_EXPENSES);
	const totals = $derived(totalsOf(rows));
	const shares = $derived(categoryTotals(rows));

	const metrics = $derived([
		{
			id: 'total',
			label: `Total claimed (${SEED_CURRENCY})`,
			value: totals.total,
			comparison: {
				figure: PREVIOUS_MONTH_TOTALS.total,
				label: 'last month',
				trend: trendOf(totals.total, PREVIOUS_MONTH_TOTALS.total)
			}
		},
		{
			id: 'approved',
			label: `Approved (${SEED_CURRENCY})`,
			value: totals.approved,
			comparison: {
				figure: PREVIOUS_MONTH_TOTALS.approved,
				label: 'last month',
				trend: trendOf(totals.approved, PREVIOUS_MONTH_TOTALS.approved)
			}
		},
		{
			id: 'awaiting',
			label: `Awaiting approval (${SEED_CURRENCY})`,
			value: totals.awaiting,
			subtext: `${totals.awaitingCount} submitted`
		},
		{
			id: 'drafts',
			label: 'Drafts',
			value: String(totals.drafts),
			subtext: 'Not yet submitted'
		}
	]);

	const columns: DataTableColumn<SeedExpense>[] = [
		{ id: 'title', header: 'Expense', kind: 'text', accessor: (row) => row.title, priority: 'primary' },
		{ id: 'category', header: 'Category', kind: 'text', accessor: (row) => row.category, priority: 'secondary' },
		{ id: 'date', header: 'Date', kind: 'date', accessor: (row) => row.date, priority: 'secondary' },
		{ id: 'amount', header: `Amount (${SEED_CURRENCY})`, kind: 'money', accessor: (row) => row.amount, priority: 'primary' },
		{ id: 'status', header: 'Status', kind: 'status', accessor: (row) => row.status }
	];

	const breakdownItems = $derived(
		shares.map((share) => ({
			id: share.category,
			label: share.category,
			amountText: share.amount,
			sharePercent: share.sharePercent
		}))
	);

	const loadError = 'The expenses could not be loaded. Reload the page to try again.';
</script>

<div data-state={state}>
	<PageFrame
		title="Expenses"
		description="Expenses you claimed, with their state, for the current month."
	>
		{#snippet actions()}
			<Button href="#new-expense" data-command="new-expense">New expense</Button>
		{/snippet}
		<Stack gap="group">
			<div data-region="summary">
				<MetricStrip items={metrics} />
			</div>
			<Split aside="end" asideWidth="md" gap="group">
				{#snippet mainContent()}
					<div data-region="results">
						{#if state === 'empty'}
							<EmptyState
								kind="first-use"
								title="No expenses yet"
								description="Expenses you claim this month appear here once you add them."
							/>
						{:else}
							<DataTable
								rows={state === 'error' ? [] : rows}
								{columns}
								getRowId={(row) => row.id}
								caption="Expenses this month"
								emptyTitle="No expenses yet"
								error={state === 'error' ? loadError : null}
							/>
						{/if}
					</div>
				{/snippet}
				{#snippet asideContent()}
					<div data-region="aside">
						<BreakdownList
							title="By category"
							subtitle={`Share of the ${SEED_CURRENCY} total`}
							items={breakdownItems}
							emptyText="No amounts to break down yet."
						/>
					</div>
				{/snippet}
			</Split>
		</Stack>
	</PageFrame>
</div>
