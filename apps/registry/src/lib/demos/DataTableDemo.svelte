<script lang="ts">
	import DataTable from '#blocks/DataTable.svelte';
	import {
		computeSummaryCells,
		type DataTableColumn,
		type DataTableSortState
	} from '#blocks/table-helpers.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	interface DemoRow {
		id: string;
		name: string;
		category: string;
		amount: number;
		status: string;
		updated: string;
	}

	const baseRows: DemoRow[] = [
		{ id: 'row-1', name: 'Quarterly report', category: 'Reports', amount: 1240.5, status: 'Approved', updated: 'Jan 12, 2026' },
		{ id: 'row-2', name: 'Team offsite', category: 'Events', amount: 860, status: 'Pending', updated: 'Jan 18, 2026' },
		{ id: 'row-3', name: 'Software licences', category: 'Services', amount: 432.99, status: 'Approved', updated: 'Jan 20, 2026' },
		{ id: 'row-4', name: 'Office supplies', category: 'Supplies', amount: 148.25, status: 'Draft', updated: 'Jan 22, 2026' },
		{ id: 'row-5', name: 'Travel to client site', category: 'Travel', amount: 612.4, status: 'Pending', updated: 'Jan 25, 2026' },
		{ id: 'row-6', name: 'Website maintenance', category: 'Services', amount: 980, status: 'Approved', updated: 'Jan 28, 2026' }
	];

	const extraRows: DemoRow[] = [
		{ id: 'row-7', name: 'Conference tickets with a very long item name that wraps', category: 'Events', amount: 2150, status: 'Pending', updated: 'Feb 2, 2026' },
		{ id: 'row-8', name: 'Hardware replacement', category: 'Equipment', amount: 1899.99, status: 'Draft', updated: 'Feb 3, 2026' },
		{ id: 'row-9', name: 'Training course', category: 'Services', amount: 540, status: 'Approved', updated: 'Feb 5, 2026' },
		{ id: 'row-10', name: 'Courier delivery', category: 'Travel', amount: 96.5, status: 'Pending', updated: 'Feb 6, 2026' },
		{ id: 'row-11', name: 'Venue hire', category: 'Events', amount: 1750, status: 'Approved', updated: 'Feb 9, 2026' },
		{ id: 'row-12', name: 'Printed materials', category: 'Supplies', amount: 324.75, status: 'Draft', updated: 'Feb 11, 2026' }
	];

	const rows = $derived(stress ? [...baseRows, ...extraRows] : baseRows);

	const columns: DataTableColumn<DemoRow>[] = $derived([
		{ id: 'name', header: 'Item', accessor: (row) => row.name, sortable: true },
		{ id: 'category', header: 'Category', accessor: (row) => row.category, priority: 'secondary', sortable: true },
		{
			id: 'amount',
			header: 'Amount',
			accessor: (row) => row.amount,
			align: 'right',
			numeric: true,
			sortable: true,
			summaryValue: (row) => row.amount,
			summaryFormat: (total) => formatAmountText(locale, total)
		},
		{ id: 'status', header: 'Status', accessor: (row) => row.status, priority: 'secondary' },
		{ id: 'updated', header: 'Updated', accessor: (row) => row.updated, priority: 'optional' }
	]);

	const summaryCells = $derived(computeSummaryCells(rows, columns));
	let sorting = $state<DataTableSortState[]>([{ id: 'amount', desc: true }]);
	let selectedIds = $state<string[]>([]);
</script>

<DataTable
	{rows}
	{columns}
	{summaryCells}
	summaryLabel="Total"
	caption="Sample items"
	density={stress ? 'compact' : 'default'}
	surface="framed"
	getRowId={(row) => row.id}
	rowHref={() => '#demo-row'}
	rowActions={() => [
		{ label: 'Open', href: '#demo-row' },
		{ label: 'Archive', destructive: true }
	]}
	selectable
	bind:selectedIds
	{sorting}
	onSortChange={(next) => (sorting = next)}
>
	{#snippet toolbar()}
		<p class="text-sm text-muted-foreground">{formatCountText(locale, rows.length)} items</p>
	{/snippet}
</DataTable>
