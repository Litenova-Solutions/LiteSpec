<script lang="ts">
	import ListPage, { type ListPageLabelsFor, type RowFor } from '#blocks/ListPage.svelte';
	import DetailDrawer from '#blocks/DetailDrawer.svelte';
	import MetricStrip from '#blocks/MetricStrip.svelte';
	import type { TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// Demo data: expenses in USD, every instant at +01:00 so the table states the zone once.
	const statuses = ['draft', 'submitted', 'approved'] as const;
	const titles = [
		'Client lunch',
		'Train tickets to the regional office',
		'Software licence renewal',
		'Printer paper',
		'Taxi from the airport',
		'Hotel, two nights for the audit visit',
		'Conference fee',
		'Team dinner',
		'Courier delivery',
		'Venue hire for the offsite',
		'Books for the course',
		'Parking'
	];

	// Whole units and cents as integers, so the demo amounts stay exact decimal text.
	function exactAmount(units: number, cents: number): string {
		return `${units}.${String(cents).padStart(2, '0')}`;
	}

	const allRows = $derived<RowFor<typeof contract>[]>(
		Array.from({ length: stress ? 12 : 8 }, (_, index) => {
		const day = String(10 + index).padStart(2, '0');
		const long = stress && index % 3 === 1;
		const title = titles[index % titles.length] ?? 'Expense';
		return {
			reference: `EXP-${String(1000 + index)}`,
			title: long ? `${title} with the full description of the business purpose and the attendees` : title,
			amount: { amount: exactAmount(20 + index * 37, (index * 13) % 100), currency: 'USD' },
			status: statuses[index % statuses.length] ?? 'draft',
			submittedAt: `2026-12-${day}T09:${String((index * 7) % 60).padStart(2, '0')}:00+01:00`
		};
		})
	);

	let unpaged = $state(false);

	const contract = $derived({
		columns: [
			{ name: 'reference', kind: 'id' },
			{ name: 'title', kind: 'text' },
			{ name: 'amount', kind: 'money' },
			{ name: 'status', kind: 'status' },
			{ name: 'submittedAt', kind: 'date-time' }
		] as const,
		list: {
			filters: [{ name: 'status', choices: statuses }],
			identity: 'reference',
			defaultLimit: unpaged ? null : 5
		}
	});

	const labels = $derived<ListPageLabelsFor<typeof contract>>({
		title: stress ? 'Expenses awaiting review for the complete reporting period' : 'Expenses',
		description: 'A list page: one toolbar with the filter and the count, the results, a bulk bar, and a pager past one page.',
		columns: {
			reference: 'Reference',
			title: 'Expense',
			amount: 'Amount',
			status: 'Status',
			submittedAt: 'Submitted'
		},
		filters: { status: 'Status' },
		choices: {
			status: { draft: 'Draft', submitted: 'Submitted', approved: 'Approved' }
		},
		tones: {
			status: { draft: 'neutral', submitted: 'info', approved: 'positive' }
		},
		all: 'All',
		count: (total) => `${total} expenses`,
		retry: 'Try again',
		zone: (zone) => `Times in ${zone}`,
		states: {
			'first-use': {
				title: 'No expenses yet',
				description: 'Expenses you add appear here.'
			},
			'no-results': {
				title: 'No expenses match this filter',
				description: 'Choose another status to see other expenses.'
			}
		}
	});

	const states: readonly TemplateState[] = ['ready', 'loading', 'first-use', 'no-results', 'error', 'forbidden'];
	let chosen = $state<TemplateState>('ready');
	let applied = $state<Record<string, string | null>>({});
	let pageIndex = $state(0);
	let drawerOpen = $state(false);
	let status = $state('');

	const matching = $derived(
		allRows.filter((row) => {
			const wanted = applied.status;
			return wanted === null || wanted === undefined || wanted === '' || row.status === wanted;
		})
	);
	const emptyFor = $derived<TemplateState | null>(matching.length === 0 ? (applied.status ? 'no-results' : 'first-use') : null);
	const drawn = $derived<TemplateState>(chosen === 'ready' && emptyFor !== null ? emptyFor : chosen);
	const pageRows = $derived(unpaged ? matching : matching.slice(pageIndex * 5, pageIndex * 5 + 5));
	const shownRows = $derived(drawn === 'loading' || drawn === 'error' || drawn === 'forbidden' ? [] : pageRows);
	const first = $derived(matching[0]);

	function setFilter(name: string, value: string | null): void {
		applied = { ...applied, [name]: value };
		pageIndex = 0;
	}

	const commands: TemplateCommand[] = [{ id: 'new-expense', label: 'New expense', href: '#new-expense', primary: true }];
</script>

<div class="flex flex-wrap items-center gap-2" aria-label="Demo state">
	{#each states as token (token)}
		<Button
			size="sm"
			variant={chosen === token ? 'default' : 'outline'}
			aria-pressed={chosen === token}
			onclick={() => (chosen = token)}>{token}</Button
		>
	{/each}
</div>

<div class="mt-2 flex flex-wrap items-center gap-2" aria-label="Demo paging">
	<Button
		size="sm"
		variant={unpaged ? 'default' : 'outline'}
		aria-pressed={unpaged}
		onclick={() => {
			unpaged = !unpaged;
			pageIndex = 0;
		}}>Every row on one page</Button
	>
</div>

<div class="mt-3">
	<ListPage
		{contract}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
		{labels}
		rows={shownRows}
		total={drawn === 'first-use' ? 0 : matching.length}
		{pageIndex}
		appliedFilters={applied}
		state={drawn}
		{commands}
		onFilter={setFilter}
		onRetry={() => (status = 'Retried the list from the error state.')}
		onPage={(next) => (pageIndex = next)}
		rowHref={(row) => `#${row.reference}`}
	>
		{#snippet summary()}
			<MetricStrip items={[{ id: 'matching', label: 'Matching expenses', value: String(matching.length) }]} />
		{/snippet}

		{#snippet bulkBar()}
			<div class="flex flex-wrap items-center gap-2">
				<Button size="sm" variant="outline" onclick={() => (status = `Approved ${pageRows.length} expenses on this page.`)}>
					Approve this page
				</Button>
				<Button size="sm" variant="outline" onclick={() => (drawerOpen = true)} disabled={first === undefined}>
					Show first expense
				</Button>
			</div>
		{/snippet}

		{#snippet detailDrawer()}
			<DetailDrawer
				bind:open={drawerOpen}
				title={first === undefined ? 'Details' : String(first.title)}
				description={first === undefined ? undefined : String(first.reference)}
				size="md"
			>
				{#if first !== undefined}
					<dl class="space-y-3">
						<div class="flex items-baseline justify-between gap-4">
							<dt class="text-sm text-muted-foreground">Status</dt>
							<dd class="text-sm">{String(first.status)}</dd>
						</div>
					</dl>
				{/if}
			</DetailDrawer>
		{/snippet}
	</ListPage>
</div>

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
