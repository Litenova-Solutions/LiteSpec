<script lang="ts">
	import ActiveFilterChips from '#blocks/ActiveFilterChips.svelte';
	import type { ActiveFilterChip } from '#blocks/ActiveFilterChips.svelte';
	import FacetPopover from '#blocks/FacetPopover.svelte';
	import PaginationBar from '#blocks/PaginationBar.svelte';
	import RangePopover from '#blocks/RangePopover.svelte';
	import TableToolbar from '#blocks/TableToolbar.svelte';
	import TableViewControls from '#blocks/TableViewControls.svelte';
	import type { TableGroupOption, TableViewColumn } from '#blocks/TableViewControls.svelte';
	import { createClientTableQuery } from '#blocks/client-table-query.svelte.js';
	import {
		downloadCsv,
		serializeCsv,
		type DataTableDensity,
		type DataTableSubtotal,
		type FilterTab
	} from '#blocks/table-helpers.js';
	import {
		checkRange,
		clearedRange,
		deriveFilterChips,
		facetOptionsFor,
		groupFilteredRows,
		isInRange,
		type FilterChipSpec,
		type RangeApplied,
		type ToolbarFilterEntry
	} from '#blocks/table-toolbar-helpers.js';
	import * as Select from '#lib/components/ui/select/index.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	// Amounts are exact decimal text, so the range and the subtotals compare and
	// add without float error.
	interface ExpenseRow {
		id: string;
		item: string;
		category: string;
		amount: string;
		status: string;
		stage: 'open' | 'closed';
		owner: 'mine' | 'team';
		date: string;
		reference: string;
	}

	interface StatusEntry {
		label: string;
		stage: 'open' | 'closed';
	}

	const categories = ['Travel', 'Lodging', 'Meals', 'Software', 'Equipment', 'Services'];
	const shortStatuses: StatusEntry[] = [
		{ label: 'Approved', stage: 'open' },
		{ label: 'Pending', stage: 'open' },
		{ label: 'Paid', stage: 'closed' },
		{ label: 'Rejected', stage: 'closed' }
	];
	const longStatuses: StatusEntry[] = [
		{ label: 'Approved and reimbursed to the employee account', stage: 'open' },
		{ label: 'Pending review by a budget manager', stage: 'open' },
		{ label: 'Paid from the company account', stage: 'closed' },
		{ label: 'Rejected and returned for correction', stage: 'closed' }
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

	// The rows cycle through short lists, so an index past the end wraps to the start.
	function cycle<T>(list: readonly T[], index: number): T {
		const value = list[index % list.length];
		if (value === undefined) throw new Error('A cycled list must not be empty.');
		return value;
	}

	const allRows: ExpenseRow[] = $derived.by(() => {
		const count = stress ? 1100 : 24;
		return Array.from({ length: count }, (_, i) => {
			const status = cycle(statuses, i);
			const whole = ((i * 53) % 1800) + 12;
			const cents = String((i * 7) % 100).padStart(2, '0');
			return {
				id: `expense-${i + 1}`,
				item:
					stress && i % 3 === 0
						? `${cycle(items, i)} with supporting documentation attached`
						: cycle(items, i),
				category: cycle(categories, i),
				amount: `${whole}.${cents}`,
				status: status.label,
				stage: status.stage,
				owner: i % 3 === 0 ? 'mine' : 'team',
				date: `${months[i % months.length]} ${(i % 28) + 1}, 2026`,
				reference: `EXP-${1000 + i}`
			};
		});
	});

	// The amount range is applied to the rows before the query sees them, so the
	// range uses the exact decimal comparison in table-toolbar-helpers.ts.
	function initialRange(): RangeApplied {
		return stress ? { min: '100', max: '1000' } : clearedRange();
	}

	let range = $state<RangeApplied>(initialRange());
	const rangedRows = $derived(allRows.filter((row) => isInRange(row.amount, range)));

	// One query owns the search, the facet selections and the paging. The stage
	// facet is the view tab.
	function initialFacets(): Record<string, string[]> {
		return { status: stress ? longStatuses.slice(0, 3).map((entry) => entry.label) : ['Approved'] };
	}

	const query = createClientTableQuery<ExpenseRow>({
		rows: () => rangedRows,
		searchText: (row) => [row.item, row.reference, row.category, row.status],
		facets: [
			{ id: 'status', values: (row) => row.status },
			{ id: 'category', values: (row) => row.category },
			{ id: 'owner', values: (row) => row.owner },
			{ id: 'stage', values: (row) => row.stage }
		],
		initialFacets: initialFacets(),
		pageSize: 10
	});

	let activeTab = $state('all');
	let hiddenColumns = $state<string[]>(['reference']);
	let density = $state<DataTableDensity>('default');
	let groupBy = $state('');
	let exportStatus = $state('');

	function bandKey(amount: number): string {
		if (amount < 100) return 'under-100';
		if (amount <= 1000) return 'mid-band';
		return 'over-1000';
	}

	// Band labels follow the locale at render time.
	function bandLabel(key: string): string {
		if (key === 'under-100') return `Under ${formatAmountText(locale, 100)}`;
		if (key === 'mid-band') return `${formatAmountText(locale, 100)} to ${formatAmountText(locale, 1000)}`;
		if (key === 'over-1000') return `Over ${formatAmountText(locale, 1000)}`;
		return key;
	}

	// Each group id names its key, its label and the order of its groups.
	const groupers = $derived<Record<string, { key: (row: ExpenseRow) => string; label?: (key: string) => string; order: readonly string[] }>>({
		category: { key: (row) => row.category, order: categories },
		status: { key: (row) => row.status, order: statuses.map((entry) => entry.label) },
		'amount-band': {
			key: (row) => bandKey(Number(row.amount)),
			label: bandLabel,
			order: ['under-100', 'mid-band', 'over-1000']
		}
	});

	const groupOptions: TableGroupOption[] = [
		{ id: 'category', label: 'Category' },
		{ id: 'status', label: 'Status' },
		{ id: 'amount-band', label: 'Amount band' }
	];

	const groupSubtotal: DataTableSubtotal<ExpenseRow> = {
		value: (row) => row.amount,
		format: (total) => formatAmountText(locale, Number(total))
	};

	// Groups cover every filtered row, so the grouped view draws all of them and
	// leaves paging off.
	const groups = $derived.by(() => {
		const grouper = groupers[groupBy];
		if (grouper === undefined) return undefined;
		return groupFilteredRows(query.filteredRows, grouper.key, grouper.label, grouper.order, groupSubtotal);
	});

	const tabs: FilterTab[] = [
		{ value: 'all', label: 'All' },
		{ value: 'open', label: 'Open' },
		{ value: 'closed', label: 'Closed' }
	];

	const facetLabels: Record<string, string> = {
		status: 'Status',
		category: 'Category',
		owner: 'Submitted by'
	};

	function facetValueLabel(facetId: string | undefined, value: string | undefined): string {
		if (value === undefined) return '';
		if (facetId === 'owner') return value === 'mine' ? 'Only mine' : 'Team';
		return value;
	}

	function setFacet(facetId: string, values: string[]): void {
		query.facets = { ...query.facets, [facetId]: values };
		query.pageIndex = 0;
	}

	function setSingleFacet(facetId: string, value: string): void {
		setFacet(facetId, value === 'all' ? [] : [value]);
	}

	function selectTab(value: string): void {
		setSingleFacet('stage', value);
	}

	const categoryValue = $derived(query.facets.category?.[0] ?? 'all');
	const ownerValue = $derived(query.facets.owner?.[0] ?? 'all');

	const statusCounts = $derived(query.facetCounts('status'));
	const statusOptions = $derived(
		facetOptionsFor(
			statuses.map((entry) => entry.label),
			statusCounts
		)
	);

	const presets = $derived([
		{ label: `Under ${formatCountText(locale, 100)}`, max: 100 },
		{ label: `${formatCountText(locale, 100)} to ${formatCountText(locale, 1000)}`, min: 100, max: 1000 },
		{ label: `Over ${formatCountText(locale, 1000)}`, min: 1000 }
	]);

	// The range changes only when the user chooses Apply, a preset is only staged.
	function applyRange(min: string, max: string): void {
		const check = checkRange(min, max);
		if (check.range === null) return;
		range = check.range;
		query.pageIndex = 0;
	}

	function clearRange(): void {
		range = clearedRange();
		query.pageIndex = 0;
	}

	// The applied filters as one list. The stage facet is left out by
	// deriveFilterChips, so the view tab never repeats as a chip.
	const entries: ToolbarFilterEntry[] = $derived([
		...query.activeFilters.map((filter) => ({
			kind: filter.kind,
			facetId: filter.facetId,
			value: filter.value,
			values: filter.values
		})),
		{ kind: 'range', range }
	]);
	const chipSpecs = $derived(deriveFilterChips(entries, ['stage']));

	function chipLabel(spec: FilterChipSpec): string {
		if (spec.kind === 'search') return 'Search';
		if (spec.kind === 'range') return 'Amount';
		return facetLabels[spec.facetId ?? ''] ?? spec.facetId ?? '';
	}

	function chipValue(spec: FilterChipSpec): string {
		if (spec.kind === 'range') return `${spec.range?.min ?? '0'} to ${spec.range?.max ?? 'any'}`;
		if (spec.kind === 'facet') return facetValueLabel(spec.facetId, spec.value);
		return spec.value ?? '';
	}

	function removeChip(spec: FilterChipSpec): void {
		if (spec.kind === 'search') {
			query.search = '';
		} else if (spec.kind === 'range') {
			clearRange();
		} else if (spec.facetId !== undefined) {
			setFacet(
				spec.facetId,
				(query.facets[spec.facetId] ?? []).filter((entry) => entry !== spec.value)
			);
		}
	}

	const chips: ActiveFilterChip[] = $derived(
		chipSpecs.map((spec) => ({
			id: spec.id,
			label: chipLabel(spec),
			value: chipValue(spec),
			onRemove: () => removeChip(spec)
		}))
	);

	const hasActiveFilters = $derived(chips.length > 0 || activeTab !== 'all');

	function resetAll(): void {
		query.resetAll();
		range = clearedRange();
		activeTab = 'all';
	}

	const viewColumns: TableViewColumn[] = [
		{ id: 'item', header: 'Item', hideable: false },
		{ id: 'category', header: 'Category' },
		{ id: 'amount', header: 'Amount' },
		{ id: 'status', header: 'Status' },
		{ id: 'date', header: 'Date' },
		{ id: 'reference', header: 'Reference' }
	];
	const visibleColumns = $derived(viewColumns.filter((column) => !hiddenColumns.includes(column.id)));

	function cellText(row: ExpenseRow, columnId: string): string {
		if (columnId === 'amount') return formatAmountText(locale, Number(row.amount));
		if (columnId === 'item') return row.item;
		if (columnId === 'category') return row.category;
		if (columnId === 'status') return row.status;
		if (columnId === 'date') return row.date;
		return row.reference;
	}

	function csvValue(row: ExpenseRow, columnId: string): string {
		return columnId === 'amount' ? row.amount : cellText(row, columnId);
	}

	function exportExpenses(): void {
		const specs = visibleColumns.map((column) => ({
			header: column.header,
			value: (row: ExpenseRow) => csvValue(row, column.id)
		}));
		const csv = serializeCsv(query.filteredRows, specs);
		const downloaded = downloadCsv('claimwick-expenses.csv', csv);
		exportStatus = downloaded
			? 'Exported the filtered expenses to claimwick-expenses.csv.'
			: 'Export did not start in this browser.';
	}

	const densityClass = $derived(
		density === 'compact' ? 'py-1.5' : density === 'comfortable' ? 'py-3.5' : 'py-2.5'
	);
	const tableTextClass = $derived(density === 'compact' ? 'text-xs' : 'text-sm');
</script>

<div class="space-y-3">
	<TableToolbar
		bind:search={query.search}
		{tabs}
		bind:activeTab
		onTabChange={selectTab}
		{hasActiveFilters}
		onReset={resetAll}
		searchPlaceholder="Search expenses"
		searchAriaLabel="Search expenses"
		tabsAriaLabel="Expense view"
	>
		{#snippet filters()}
			<FacetPopover
				title="Status"
				options={statusOptions}
				selected={query.facets.status ?? []}
				onChange={(next) => setFacet('status', next)}
				searchable={true}
				searchPlaceholder="Search statuses"
			/>
			<RangePopover
				title="Amount"
				min={range.min ?? ''}
				max={range.max ?? ''}
				{presets}
				onApply={applyRange}
				onClear={clearRange}
			/>
			<Select.Root type="single" value={categoryValue} onValueChange={(next) => setSingleFacet('category', next)}>
				<Select.Trigger class="w-36" aria-label="Category">
					<Select.Value placeholder="Category" />
				</Select.Trigger>
				<Select.Content>
					<Select.Item value="all" label="All categories" />
					{#each categories as category (category)}
						<Select.Item value={category} label={category} />
					{/each}
				</Select.Content>
			</Select.Root>
		{/snippet}

		{#snippet secondaryFilters()}
			<Select.Root type="single" value={ownerValue} onValueChange={(next) => setSingleFacet('owner', next)}>
				<Select.Trigger class="w-36" aria-label="Submitted by">
					<Select.Value placeholder="Submitted by" />
				</Select.Trigger>
				<Select.Content>
					<Select.Item value="all" label="Everyone" />
					<Select.Item value="mine" label="Only mine" />
					<Select.Item value="team" label="Team" />
				</Select.Content>
			</Select.Root>
		{/snippet}

		{#snippet trailing()}
			<TableViewControls
				columns={viewColumns}
				bind:hiddenColumns
				bind:density
				bind:groupBy
				{groupOptions}
				onGroupByChange={() => (query.pageIndex = 0)}
				onExport={exportExpenses}
				exportDisabled={query.totalCount === 0}
			/>
		{/snippet}
	</TableToolbar>

	<ActiveFilterChips {chips} />

	{#if exportStatus !== ''}
		<p class="text-sm text-muted-foreground" aria-live="polite">{exportStatus}</p>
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
							class={`px-3 py-2 text-xs font-medium text-muted-foreground ${column.id === 'amount' ? 'text-end' : 'text-start'}`}
						>
							{column.header}
						</th>
					{/each}
				</tr>
			</thead>
			<tbody>
				{#if query.totalCount === 0}
					<tr>
						<td colspan={Math.max(1, visibleColumns.length)} class={`px-3 text-muted-foreground ${densityClass}`}>
							No expenses match the active filters.
						</td>
					</tr>
				{:else if groups !== undefined}
					{#each groups as group (group.key)}
						<tr class="border-b bg-muted/35">
							<td colspan={Math.max(1, visibleColumns.length)} class={`px-3 font-medium ${densityClass}`}>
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
									<td class={`px-3 ${densityClass} ${column.id === 'amount' ? 'text-end tabular-nums whitespace-nowrap' : ''}`}>
										{cellText(row, column.id)}
									</td>
								{/each}
							</tr>
						{/each}
					{/each}
				{:else}
					{#each query.pagedRows as row (row.id)}
						<tr class="border-b last:border-b-0">
							{#each visibleColumns as column (column.id)}
								<td class={`px-3 ${densityClass} ${column.id === 'amount' ? 'text-end tabular-nums whitespace-nowrap' : ''}`}>
									{cellText(row, column.id)}
								</td>
							{/each}
						</tr>
					{/each}
				{/if}
			</tbody>
		</table>
	</div>

	{#if groups === undefined}
		<PaginationBar
			pageIndex={query.currentPageIndex}
			pageSize={query.pageSize}
			totalCount={query.totalCount}
			onPageChange={(next) => (query.pageIndex = next)}
			onPageSizeChange={(next) => {
				query.pageSize = next;
				query.pageIndex = 0;
			}}
		/>
	{/if}
</div>
