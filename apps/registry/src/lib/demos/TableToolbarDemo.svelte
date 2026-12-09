<script lang="ts">
	import ActiveFilterChips from '#blocks/ActiveFilterChips.svelte';
	import type { ActiveFilterChip } from '#blocks/ActiveFilterChips.svelte';
	import FacetPopover from '#blocks/FacetPopover.svelte';
	import PaginationBar from '#blocks/PaginationBar.svelte';
	import RangePopover from '#blocks/RangePopover.svelte';
	import TableViewControls from '#blocks/TableViewControls.svelte';
	import type { TableGroupOption, TableViewColumn } from '#blocks/TableViewControls.svelte';
	import {
		downloadCsv,
		groupTableRows,
		serializeCsv,
		type DataTableDensity,
		type FacetOption
	} from '#blocks/table-helpers.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	interface ExpenseRow {
		id: string;
		item: string;
		category: string;
		amount: number;
		status: string;
		date: string;
		reference: string;
	}

	const categories = ['Travel', 'Lodging', 'Meals', 'Software', 'Equipment', 'Services'];
	const shortStatuses = ['Approved', 'Pending', 'Paid', 'Rejected'];
	const longStatuses = [
		'Approved and reimbursed to the employee account',
		'Pending review by a budget manager',
		'Paid from the company account',
		'Rejected and returned for correction'
	];
	const statuses = $derived(stress ? longStatuses : shortStatuses);
	const items = [
		'Rail tickets to the client site',
		'Hotel for workshop nights',
		'Team lunch during planning',
		'Software subscription renewal',
		'Replacement laptop charger',
		'Taxi to the airport',
		'Conference tickets',
		'Printed training materials',
		'Fuel for the project vehicle',
		'Office supplies restock'
	];
	const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

	const allRows: ExpenseRow[] = $derived.by(() => {
		const count = stress ? 1100 : 24;
		return Array.from({ length: count }, (_, i) => ({
			id: `expense-${i + 1}`,
			item:
				stress && i % 3 === 0
					? `${items[i % items.length]} with supporting documentation attached`
					: items[i % items.length],
			category: categories[i % categories.length],
			amount: ((i * 53) % 1800) + 12 + ((i * 7) % 100) / 100,
			status: statuses[i % statuses.length],
			date: `${months[i % months.length]} ${(i % 28) + 1}, 2026`,
			reference: `EXP-${1000 + i}`
		}));
	});

	const facetOptions: FacetOption[] = $derived(
		statuses.map((status) => ({
			value: status,
			label: status,
			count: allRows.filter((row) => row.status === status).length
		}))
	);

	// svelte-ignore state_referenced_locally -- the showcase mounts this demo once per stress value
	let selected = $state<string[]>(
		stress ? [longStatuses[0], longStatuses[1], longStatuses[2]] : ['Approved']
	);
	// svelte-ignore state_referenced_locally -- the showcase mounts this demo once per stress value
	let rangeMin = $state(stress ? '100' : '');
	// svelte-ignore state_referenced_locally -- the showcase mounts this demo once per stress value
	let rangeMax = $state(stress ? '1000' : '');
	let pageIndex = $state(0);
	let pageSize = $state(10);
	let hiddenColumns = $state<string[]>(['reference']);
	let density = $state<DataTableDensity>('default');
	let groupBy = $state('');
	let status = $state('');

	const parsedMin = $derived(
		rangeMin.trim() !== '' && Number.isFinite(Number(rangeMin)) ? Number(rangeMin) : null
	);
	const parsedMax = $derived(
		rangeMax.trim() !== '' && Number.isFinite(Number(rangeMax)) ? Number(rangeMax) : null
	);

	const filteredRows = $derived(
		allRows.filter((row) => {
			if (selected.length > 0 && !selected.includes(row.status)) return false;
			if (parsedMin !== null && row.amount < parsedMin) return false;
			if (parsedMax !== null && row.amount > parsedMax) return false;
			return true;
		})
	);

	const pageCount = $derived(Math.max(1, Math.ceil(filteredRows.length / pageSize)));
	const safePageIndex = $derived(Math.min(pageIndex, pageCount - 1));
	const pageRows = $derived(
		filteredRows.slice(safePageIndex * pageSize, (safePageIndex + 1) * pageSize)
	);

	const viewColumns: TableViewColumn[] = [
		{ id: 'item', header: 'Item', hideable: false },
		{ id: 'category', header: 'Category' },
		{ id: 'amount', header: 'Amount' },
		{ id: 'status', header: 'Status' },
		{ id: 'date', header: 'Date' },
		{ id: 'reference', header: 'Reference' }
	];
	const visibleColumns = $derived(viewColumns.filter((column) => !hiddenColumns.includes(column.id)));

	const groupOptions: TableGroupOption[] = [
		{ id: 'category', label: 'Category' },
		{ id: 'status', label: 'Status' },
		{ id: 'amount-band', label: 'Amount band' }
	];
	const activeGroupLabel = $derived(groupOptions.find((option) => option.id === groupBy)?.label);

	function amountBand(amount: number): string {
		if (amount < 100) return `Under ${formatAmountText(locale, 100)}`;
		if (amount <= 1000) return `${formatAmountText(locale, 100)} to ${formatAmountText(locale, 1000)}`;
		return `Over ${formatAmountText(locale, 1000)}`;
	}

	const groupedPageRows = $derived.by(() => {
		if (groupBy === 'category') {
			return groupTableRows(
				pageRows,
				(row) => row.category,
				undefined,
				undefined,
				{ value: (row) => row.amount, format: (total) => formatAmountText(locale, total) }
			);
		}
		if (groupBy === 'status') {
			return groupTableRows(
				pageRows,
				(row) => row.status,
				undefined,
				statuses,
				{ value: (row) => row.amount, format: (total) => formatAmountText(locale, total) }
			);
		}
		if (groupBy === 'amount-band') {
			return groupTableRows(
				pageRows,
				(row) => amountBand(row.amount),
				undefined,
				[
					`Under ${formatAmountText(locale, 100)}`,
					`${formatAmountText(locale, 100)} to ${formatAmountText(locale, 1000)}`,
					`Over ${formatAmountText(locale, 1000)}`
				],
				{ value: (row) => row.amount, format: (total) => formatAmountText(locale, total) }
			);
		}
		return undefined;
	});

	const presets = $derived([
		{ label: `Under ${formatCountText(locale, 100)}`, max: 100 },
		{
			label: `${formatCountText(locale, 100)} to ${formatCountText(locale, 1000)}`,
			min: 100,
			max: 1000
		},
		{ label: `Over ${formatCountText(locale, 1000)}`, min: 1000 }
	]);

	const densityLabels: Record<DataTableDensity, string> = {
		compact: 'Compact',
		default: 'Default',
		comfortable: 'Comfortable'
	};
	const cellPadClass = $derived(
		density === 'compact' ? 'py-1.5' : density === 'comfortable' ? 'py-3.5' : 'py-2.5'
	);
	const tableTextClass = $derived(density === 'compact' ? 'text-xs' : 'text-sm');

	const viewSummary = $derived(
		`${formatCountText(locale, filteredRows.length)} expenses` +
			(activeGroupLabel !== undefined ? ` grouped by ${activeGroupLabel}` : '') +
			`, ${densityLabels[density]} density, ${visibleColumns.length} of ${viewColumns.length} columns shown`
	);

	const chips: ActiveFilterChip[] = $derived([
		...selected.map((value) => ({
			id: `facet-${value}`,
			label: 'Status',
			value: facetOptions.find((option) => option.value === value)?.label ?? value,
			onRemove: () => {
				selected = selected.filter((entry) => entry !== value);
				pageIndex = 0;
			}
		})),
		...(rangeMin !== '' || rangeMax !== ''
			? [
					{
						id: 'range-amount',
						label: 'Amount',
						value: `${rangeMin || '0'} to ${rangeMax || 'any'}`,
						onRemove: () => {
							rangeMin = '';
							rangeMax = '';
							pageIndex = 0;
						}
					}
				]
			: [])
	]);

	function resetAll(): void {
		selected = [];
		rangeMin = '';
		rangeMax = '';
		pageIndex = 0;
	}

	function cellText(row: ExpenseRow, columnId: string): string {
		if (columnId === 'amount') return formatAmountText(locale, row.amount);
		if (columnId === 'item') return row.item;
		if (columnId === 'category') return row.category;
		if (columnId === 'status') return row.status;
		if (columnId === 'date') return row.date;
		return row.reference;
	}

	function csvValue(row: ExpenseRow, columnId: string): string | number {
		return columnId === 'amount' ? row.amount : cellText(row, columnId);
	}

	function exportExpenses(): void {
		const specs = visibleColumns.map((column) => ({
			header: column.header,
			value: (row: ExpenseRow) => csvValue(row, column.id)
		}));
		const csv = serializeCsv(filteredRows, specs);
		const downloaded = downloadCsv('claimwick-expenses.csv', csv);
		status = downloaded
			? `Exported ${formatCountText(locale, filteredRows.length)} expense rows to claimwick-expenses.csv.`
			: 'Export did not start in this browser.';
	}
</script>

<div class="space-y-4">
	<div class="flex flex-wrap items-center gap-2">
		<FacetPopover
			title="Status"
			options={facetOptions}
			bind:selected
			searchPlaceholder="Search statuses"
			onChange={() => (pageIndex = 0)}
		/>
		<RangePopover
			title="Amount"
			bind:min={rangeMin}
			bind:max={rangeMax}
			{presets}
			onApply={() => (pageIndex = 0)}
			onClear={() => (pageIndex = 0)}
		/>
		<p class="text-sm text-muted-foreground">
			{formatCountText(locale, filteredRows.length)} expenses
		</p>
	</div>

	<ActiveFilterChips {chips} onResetAll={resetAll} />

	<div class="flex flex-wrap items-center justify-between gap-2">
		<TableViewControls
			columns={viewColumns}
			bind:hiddenColumns
			bind:density
			bind:groupBy
			{groupOptions}
			onExport={exportExpenses}
			exportDisabled={filteredRows.length === 0}
		/>
		<p class="text-sm text-muted-foreground">{viewSummary}</p>
	</div>

	{#if status !== ''}
		<p class="text-sm text-muted-foreground" aria-live="polite">{status}</p>
	{/if}

	<!-- svelte-ignore a11y_no_noninteractive_tabindex -- focusable keyboard scroll container -->
	<div
		role="region"
		tabindex={0}
		aria-label="Filtered expenses"
		class="overflow-x-auto overflow-y-hidden rounded-lg border focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
	>
		<table class={`w-full min-w-full border-collapse ${tableTextClass}`}>
			<thead>
				<tr class="border-b bg-muted/35">
					{#each visibleColumns as column (column.id)}
						<th
							scope="col"
							class={`px-3 py-2 text-xs font-medium text-muted-foreground ${column.id === 'amount' ? 'text-right' : 'text-left'}`}
						>
							{column.header}
						</th>
					{/each}
				</tr>
			</thead>
			<tbody>
				{#if pageRows.length === 0}
					<tr>
						<td
							colspan={Math.max(1, visibleColumns.length)}
							class={`px-3 text-muted-foreground ${cellPadClass}`}
						>
							No expenses match the active filters.
						</td>
					</tr>
				{:else if groupedPageRows !== undefined}
					{#each groupedPageRows as group (group.key)}
						<tr class="border-b bg-muted/35">
							<td
								colspan={Math.max(1, visibleColumns.length)}
								class={`px-3 font-medium ${cellPadClass}`}
							>
								{group.label}, {formatCountText(locale, group.rows.length)}
								{group.rows.length === 1 ? 'expense' : 'expenses'}
								{#if group.subtotalText !== undefined}
									, {group.subtotalText}
								{/if}
							</td>
						</tr>
						{#each group.rows as row (row.id)}
							<tr class="border-b last:border-b-0">
								{#each visibleColumns as column (column.id)}
									<td
										class={`px-3 ${cellPadClass} ${column.id === 'amount' ? 'text-right tabular-nums whitespace-nowrap' : ''}`}
									>
										{cellText(row, column.id)}
									</td>
								{/each}
							</tr>
						{/each}
					{/each}
				{:else}
					{#each pageRows as row (row.id)}
						<tr class="border-b last:border-b-0">
							{#each visibleColumns as column (column.id)}
								<td
									class={`px-3 ${cellPadClass} ${column.id === 'amount' ? 'text-right tabular-nums whitespace-nowrap' : ''}`}
								>
									{cellText(row, column.id)}
								</td>
							{/each}
						</tr>
					{/each}
				{/if}
			</tbody>
		</table>
	</div>

	<PaginationBar
		pageIndex={safePageIndex}
		{pageSize}
		totalCount={filteredRows.length}
		onPageChange={(next) => (pageIndex = next)}
		onPageSizeChange={(next) => {
			pageSize = next;
			pageIndex = 0;
		}}
	/>
</div>
