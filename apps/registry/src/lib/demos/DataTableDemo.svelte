<script lang="ts">
	import DataTable from '#blocks/DataTable.svelte';
	import {
		computeSummaryCells,
		defaultHiddenColumnIds,
		groupTableRows,
		toggleHiddenColumn,
		type DataTableColumn,
		type DataTableDensity,
		type DataTableRowAction,
		type DataTableSortState,
		type DataTableSurface
	} from '#blocks/table-helpers.js';
	import ArchiveIcon from '@lucide/svelte/icons/archive';
	import EyeIcon from '@lucide/svelte/icons/eye';
	import PencilIcon from '@lucide/svelte/icons/pencil';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	interface DemoRow {
		id: string;
		name: string;
		category: string;
		amount: string;
		status: string;
		updated: string;
	}

	type ViewState = 'ready' | 'loading' | 'empty' | 'error';

	let allRows = $state<DemoRow[]>([
		{ id: 'row-1', name: 'Quarterly report', category: 'Reports', amount: '1240.50', status: 'Approved', updated: 'Jan 12, 2026' },
		{ id: 'row-2', name: 'Team offsite', category: 'Events', amount: '860.00', status: 'Pending', updated: 'Jan 18, 2026' },
		{ id: 'row-3', name: 'Software licences', category: 'Services', amount: '432.99', status: 'Approved', updated: 'Jan 20, 2026' },
		{ id: 'row-4', name: 'Office supplies', category: 'Supplies', amount: '148.25', status: 'Draft', updated: 'Jan 22, 2026' },
		{ id: 'row-5', name: 'Travel to client site', category: 'Travel', amount: '612.40', status: 'Pending', updated: 'Jan 25, 2026' },
		{ id: 'row-6', name: 'Website maintenance', category: 'Services', amount: '980.00', status: 'Approved', updated: 'Jan 28, 2026' },
		{ id: 'row-7', name: 'Conference tickets with a very long item name that wraps', category: 'Events', amount: '2150.00', status: 'Pending', updated: 'Feb 2, 2026' },
		{ id: 'row-8', name: 'Hardware replacement', category: 'Equipment', amount: '1899.99', status: 'Draft', updated: 'Feb 3, 2026' },
		{ id: 'row-9', name: 'Training course', category: 'Services', amount: '540.00', status: 'Approved', updated: 'Feb 5, 2026' },
		{ id: 'row-10', name: 'Courier delivery', category: 'Travel', amount: '96.50', status: 'Pending', updated: 'Feb 6, 2026' },
		{ id: 'row-11', name: 'Venue hire', category: 'Events', amount: '1750.00', status: 'Approved', updated: 'Feb 9, 2026' },
		{ id: 'row-12', name: 'Printed materials', category: 'Supplies', amount: '324.75', status: 'Draft', updated: 'Feb 11, 2026' }
	]);

	let extraRows = $state<DemoRow[]>([
		{ id: 'stress-1', name: 'Annual compliance review with external auditors and the full supporting evidence pack', category: 'Reports and compliance documentation', amount: '3240.75', status: 'Pending review by the finance team', updated: 'Feb 14, 2026' },
		{ id: 'stress-2', name: 'Multi-site office relocation catering and equipment transport coordination', category: 'Services and logistics', amount: '1980.00', status: 'Approved', updated: 'Feb 16, 2026' },
		{ id: 'stress-3', name: 'Replacement laptops for the entire operations department including setup', category: 'Equipment', amount: '5420.40', status: 'Pending', updated: 'Feb 18, 2026' },
		{ id: 'stress-4', name: 'Training programme with externally accredited instructors for new starters', category: 'People development', amount: '2890.00', status: 'Draft', updated: 'Feb 20, 2026' },
		{ id: 'stress-5', name: 'Quarterly travel bookings for consultants visiting regional client offices', category: 'Travel', amount: '1765.20', status: 'Approved', updated: 'Feb 22, 2026' },
		{ id: 'stress-6', name: 'Printed annual report with photography, typesetting and distribution', category: 'Reports and compliance documentation', amount: '4310.00', status: 'Pending', updated: 'Feb 24, 2026' },
		{ id: 'stress-7', name: 'Venue hire for the national staff conference with accessible facilities', category: 'Events', amount: '7650.60', status: 'Pending review by the finance team', updated: 'Feb 26, 2026' },
		{ id: 'stress-8', name: 'Office supplies restock for twelve months including recycled paper stock', category: 'Supplies', amount: '918.30', status: 'Approved', updated: 'Feb 28, 2026' },
		{ id: 'stress-9', name: 'Software subscription renewals for design, accounting and support tools', category: 'Services and logistics', amount: '2214.99', status: 'Draft', updated: 'Mar 2, 2026' },
		{ id: 'stress-10', name: 'Courier delivery of signed contracts to regional offices this month', category: 'Travel', amount: '342.50', status: 'Pending', updated: 'Mar 4, 2026' },
		{ id: 'stress-11', name: 'Website accessibility audit remediation and independent re-test', category: 'People development', amount: '3875.00', status: 'Approved', updated: 'Mar 6, 2026' },
		{ id: 'stress-12', name: 'Equipment maintenance contract covering printers in every regional office', category: 'Equipment', amount: '1548.80', status: 'Pending', updated: 'Mar 8, 2026' }
	]);

	let status = $state('');
	let sorting = $state<DataTableSortState[]>([{ id: 'amount', desc: true }]);
	let selectedIds = $state<string[]>([]);
	let surface = $state<DataTableSurface>('ledger');
	let density = $state<DataTableDensity>('default');
	let viewState = $state<ViewState>('ready');
	let grouped = $state(false);
	let showSummary = $state(true);
	let localStress = $state(false);
	let selectable = $state(true);
	let expandable = $state(true);
	let hasMore = $state(false);
	let showFooter = $state(false);
	let hiddenColumns = $state<string[]>([]);

	const columns: DataTableColumn<DemoRow>[] = $derived([
		{ id: 'name', header: 'Item', kind: 'text', accessor: (row) => row.name, sortable: true, hideable: false },
		{ id: 'category', header: 'Category', kind: 'text', accessor: (row) => row.category, priority: 'secondary', sortable: true },
		{
			id: 'amount',
			header: 'Amount',
			kind: 'money',
			accessor: (row) => row.amount,
			sortable: true,
			summaryValue: (row) => row.amount
		},
		{ id: 'status', header: 'Status', kind: 'status', accessor: (row) => row.status },
		{ id: 'updated', header: 'Updated', kind: 'date', accessor: (row) => row.updated, priority: 'optional' }
	]);

	let hiddenColumnsInitialized = false;
	$effect(() => {
		if (!hiddenColumnsInitialized) {
			hiddenColumnsInitialized = true;
			hiddenColumns = defaultHiddenColumnIds(columns);
		}
	});

	const stressActive = $derived(stress || localStress);
	const baseRows = $derived(stressActive ? [...allRows, ...extraRows] : allRows.slice(0, 6));
	const rows = $derived(viewState === 'empty' ? [] : baseRows);

	const summaryCells = $derived(computeSummaryCells(rows, columns));
	const groups = $derived(
		grouped
			? groupTableRows(rows, (row) => row.category, undefined, undefined, {
					value: (row) => row.amount,
					format: (total) => total
				})
			: undefined
	);

	function toggleClass(active: boolean): string {
		return [
			'inline-flex h-8 items-center rounded-md border px-2.5 text-xs font-medium',
			active
				? 'border-border bg-secondary text-secondary-foreground'
				: 'border-input bg-background text-muted-foreground hover:text-foreground'
		].join(' ');
	}

	function toggleColumn(columnId: string): void {
		hiddenColumns = toggleHiddenColumn(hiddenColumns, columnId, columns);
	}

	function archiveRows(ids: string[]): void {
		const available = [...allRows, ...extraRows];
		const names = available.filter((row) => ids.includes(row.id)).map((row) => row.name);
		allRows = allRows.filter((row) => !ids.includes(row.id));
		extraRows = extraRows.filter((row) => !ids.includes(row.id));
		selectedIds = selectedIds.filter((id) => !ids.includes(id));
		status =
			names.length === 1
				? `Archived ${names[0]}.`
				: `Archived ${formatCountText(locale, names.length)} items.`;
	}

	function openRow(row: DemoRow): DataTableRowAction {
		return {
			label: 'Open',
			onSelect: () => {
				status = `Opened ${row.name}.`;
			}
		};
	}

	// Two actions: the Open action has an icon, so it shows as an icon button; Archive is labelled.
	function rowActionsFor(row: DemoRow): DataTableRowAction[] {
		return [
			{ ...openRow(row), icon: EyeIcon },
			{ label: 'Archive', destructive: true, onSelect: () => archiveRows([row.id]) }
		];
	}

	// One action: shows as a labelled button in each row.
	function openOnlyActionsFor(row: DemoRow): DataTableRowAction[] {
		return [openRow(row)];
	}

	// Three actions: the table shows them as a menu in each row.
	function menuActionsFor(row: DemoRow): DataTableRowAction[] {
		return [
			openRow(row),
			{ label: 'Rename', icon: PencilIcon, onSelect: () => (status = `Rename ${row.name} opened.`) },
			{ label: 'Archive', icon: ArchiveIcon, destructive: true, onSelect: () => archiveRows([row.id]) }
		];
	}
</script>

{#snippet rowDetail(row: DemoRow)}
	<p class="text-sm text-muted-foreground">
		{row.name}: {row.category}, {row.amount}, {row.status}, updated {row.updated}.
	</p>
{/snippet}

{#snippet emptyAction()}
	<Button size="sm" variant="outline" onclick={() => (status = 'Create item opened.')}>Create item</Button>
{/snippet}

{#snippet footerNote()}
	<p class="text-xs text-muted-foreground">Amounts are exact decimal text and total without rounding.</p>
{/snippet}

<div class="space-y-3">
	{#if status !== ''}
		<p class="text-sm text-muted-foreground" aria-live="polite">{status}</p>
	{/if}

	<div class="space-y-2" role="group" aria-label="Table controls">
		<div class="flex flex-wrap items-center gap-2">
			<button type="button" aria-pressed={surface === 'ledger'} class={toggleClass(surface === 'ledger')} onclick={() => (surface = 'ledger')}>Ledger</button>
			<button type="button" aria-pressed={surface === 'framed'} class={toggleClass(surface === 'framed')} onclick={() => (surface = 'framed')}>Framed</button>
			<button type="button" aria-pressed={surface === 'plain'} class={toggleClass(surface === 'plain')} onclick={() => (surface = 'plain')}>Plain</button>
			<button type="button" aria-pressed={density === 'compact'} class={toggleClass(density === 'compact')} onclick={() => (density = 'compact')}>Compact</button>
			<button type="button" aria-pressed={density === 'default'} class={toggleClass(density === 'default')} onclick={() => (density = 'default')}>Default density</button>
			<button type="button" aria-pressed={density === 'comfortable'} class={toggleClass(density === 'comfortable')} onclick={() => (density = 'comfortable')}>Comfortable</button>
		</div>

		<div class="flex flex-wrap items-center gap-2">
			<button type="button" aria-pressed={viewState === 'ready'} class={toggleClass(viewState === 'ready')} onclick={() => (viewState = 'ready')}>Ready</button>
			<button type="button" aria-pressed={viewState === 'loading'} class={toggleClass(viewState === 'loading')} onclick={() => (viewState = 'loading')}>Loading</button>
			<button type="button" aria-pressed={viewState === 'empty'} class={toggleClass(viewState === 'empty')} onclick={() => (viewState = 'empty')}>Empty</button>
			<button type="button" aria-pressed={viewState === 'error'} class={toggleClass(viewState === 'error')} onclick={() => (viewState = 'error')}>Error</button>
			<button type="button" aria-pressed={grouped} class={toggleClass(grouped)} onclick={() => (grouped = !grouped)}>Grouped</button>
			<button type="button" aria-pressed={showSummary} class={toggleClass(showSummary)} onclick={() => (showSummary = !showSummary)}>Summary footer</button>
			<button type="button" aria-pressed={showFooter} class={toggleClass(showFooter)} onclick={() => (showFooter = !showFooter)}>Footer note</button>
			<button type="button" aria-pressed={localStress} class={toggleClass(localStress)} onclick={() => (localStress = !localStress)}>Stress rows</button>
		</div>

		<div class="flex flex-wrap items-center gap-2">
			<button type="button" aria-pressed={selectable} class={toggleClass(selectable)} onclick={() => (selectable = !selectable)}>Select rows</button>
			<button type="button" aria-pressed={expandable} class={toggleClass(expandable)} onclick={() => (expandable = !expandable)}>Expand rows</button>
			<button type="button" aria-pressed={hasMore} class={toggleClass(hasMore)} onclick={() => (hasMore = !hasMore)}>More to load</button>
		</div>

		<div class="flex flex-wrap items-center gap-2">
			{#each columns as column (column.id)}
				{@const hidden = hiddenColumns.includes(column.id)}
				<button
					type="button"
					disabled={column.hideable === false}
					aria-pressed={!hidden}
					class={toggleClass(!hidden)}
					onclick={() => toggleColumn(column.id)}
				>
					{column.header}: {column.hideable === false ? 'always visible' : hidden ? 'Show' : 'Hide'}
				</button>
			{/each}
			<button type="button" class={toggleClass(false)} onclick={() => (hiddenColumns = defaultHiddenColumnIds(columns))}>
				Reset columns
			</button>
		</div>
	</div>

	<p class="text-xs font-medium text-muted-foreground">Two row actions: an icon and a labelled button</p>
	<DataTable
		{rows}
		{columns}
		{hiddenColumns}
		summaryCells={showSummary ? summaryCells : undefined}
		summaryLabel="Total"
		caption="Sample items"
		{surface}
		{density}
		{groups}
		expandableRow={expandable ? rowDetail : undefined}
		loading={viewState === 'loading'}
		error={viewState === 'error' ? 'Items could not be loaded.' : null}
		onRetry={() => {
			viewState = 'ready';
			status = 'Items loaded.';
		}}
		emptyTitle="No items"
		emptyDescription="No items match the current view."
		emptyAction={emptyAction}
		footer={showFooter ? footerNote : undefined}
		hasMore={hasMore}
		onLoadMore={() => {
			hasMore = false;
			status = 'Loaded more items.';
		}}
		getRowId={(row) => row.id}
		onRowClick={(row) => {
			status = `Opened ${row.name}.`;
		}}
		rowActions={rowActionsFor}
		selectable={selectable}
		bind:selectedIds
		{sorting}
		onSortChange={(next) => (sorting = next)}
	>
		{#snippet toolbar()}
			<p class="text-sm text-muted-foreground">{formatCountText(locale, rows.length)} items</p>
		{/snippet}

		{#snippet bulkBar(selected: string[], clearSelection: () => void)}
			<div class="mb-3 flex flex-wrap items-center gap-2 rounded-lg border bg-muted/50 px-3 py-2">
				<p class="text-sm font-medium">
					{formatCountText(locale, selected.length)} selected
				</p>
				<div class="ms-auto flex items-center gap-2">
					<Button
						size="sm"
						variant="destructive"
						onclick={() => {
							archiveRows(selected);
							clearSelection();
						}}
					>
						Archive selected
					</Button>
					<Button size="sm" variant="outline" onclick={() => clearSelection()}>Clear selection</Button>
				</div>
			</div>
		{/snippet}
	</DataTable>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">One row action</p>
		<DataTable
			{rows}
			{columns}
			{surface}
			{density}
			caption="Items with one row action"
			loading={viewState === 'loading'}
			getRowId={(row) => row.id}
			rowActions={openOnlyActionsFor}
		/>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Three row actions, shown as a menu</p>
		<DataTable
			{rows}
			{columns}
			{surface}
			{density}
			caption="Items with three row actions"
			loading={viewState === 'loading'}
			getRowId={(row) => row.id}
			rowActions={menuActionsFor}
		/>
	</div>
</div>
