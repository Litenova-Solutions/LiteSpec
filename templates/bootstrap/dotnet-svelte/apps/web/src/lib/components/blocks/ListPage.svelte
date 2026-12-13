<script lang="ts" module>
	import type { DataTableColumnKind } from './table-helpers.js';
	import type { StatusTone } from './status-tone.js';
	import type { MomentPattern, MoneyPattern } from './value-format.js';
	import type { TemplateCommand, TemplateState } from './template-helpers.js';

	export interface ListMoney {
		amount: string;
		currency: string;
	}

	// A cell value: text for ids, text, quantities, dates and statuses; a boolean for a
	// status that is yes or no; exact money; null for no value.
	export type ListRowValue = string | boolean | ListMoney | null;
	export type ListRow = Record<string, ListRowValue>;

	// The part of a list screen contract the template reads. The generated contract
	// carries more fields; a structural subset is enough.
	export interface ListContract {
		columns: readonly { name: string; kind: DataTableColumnKind }[];
		list: {
			filters: readonly { name: string; choices: readonly string[] }[];
			identity: string;
			defaultLimit: number;
		};
	}

	export interface ListEntryFormats {
		money: MoneyPattern;
		moment: MomentPattern;
	}

	export interface ListStateCopy {
		title: string;
		description?: string;
	}

	export interface ListPageLabels {
		title: string;
		description?: string;
		// Header text by column name.
		columns: Record<string, string>;
		// Filter label by filter name.
		filters: Record<string, string>;
		// Choice text by filter name, and status text by status column name.
		choices: Record<string, Record<string, string>>;
		// Status tone by status column name and value. Neutral when absent.
		tones?: Record<string, Record<string, StatusTone>>;
		// The tab that clears a tab filter.
		all: string;
		count: (total: number) => string;
		zone: (zone: string) => string;
		states: Partial<Record<TemplateState, ListStateCopy>>;
	}
</script>

<script lang="ts">
	import DataTable from './DataTable.svelte';
	import EmptyState from './EmptyState.svelte';
	import FacetPopover from './FacetPopover.svelte';
	import PageFrame, { type PageFrameState } from './PageFrame.svelte';
	import PaginationBar from './PaginationBar.svelte';
	import Stack from './Stack.svelte';
	import StatusBadge from './StatusBadge.svelte';
	import TableToolbar from './TableToolbar.svelte';
	import type { DataTableColumn, FacetOption, FilterTab } from './table-helpers.js';
	import { showsPager } from './layout-list-detail-helpers.js';
	import { filterControlOf, listColumnPriorityOf, readForcedState, type TemplateState as State } from './template-helpers.js';
	import { formatDay, formatMoment, formatMoney, momentZone } from './value-format.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	let {
		contract,
		entryFormats,
		labels,
		rows,
		total,
		pageIndex = 0,
		appliedFilters = {},
		state: stateProp = 'ready',
		commands = [],
		onFilter = undefined,
		onPage = undefined,
		rowHref = undefined,
		summary = undefined,
		bulkBar = undefined,
		detailDrawer = undefined,
		class: className = '',
	}: {
		contract: ListContract;
		entryFormats: ListEntryFormats;
		labels: ListPageLabels;
		rows: readonly ListRow[];
		total: number;
		pageIndex?: number | undefined;
		appliedFilters?: Record<string, string | null> | undefined;
		state?: State | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		onFilter?: ((name: string, value: string | null) => void) | undefined;
		onPage?: ((pageIndex: number) => void) | undefined;
		rowHref?: ((row: ListRow) => string | null | undefined) | undefined;
		summary?: Snippet | undefined;
		bulkBar?: Snippet | undefined;
		detailDrawer?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	// The states this template draws. A forced state from the address is honored only when it is one of them.
	const drawable: readonly State[] = ['ready', 'loading', 'first-use', 'no-results', 'error', 'forbidden'];
	let forced = $state<State | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<State>(forced ?? stateProp);
	const frameState = $derived<PageFrameState>(shown === 'error' || shown === 'forbidden' ? shown : 'ready');
	const pageSize = $derived(contract.list.defaultLimit);

	function rawText(value: ListRowValue | undefined): string {
		if (value === null || value === undefined) return '';
		if (typeof value === 'object') return `${value.currency} ${value.amount}`;
		return String(value);
	}

	function choiceText(name: string, value: string): string {
		return labels.choices[name]?.[value] ?? value;
	}

	function cellText(kind: DataTableColumnKind, value: ListRowValue | undefined): string {
		if (value === null || value === undefined) return '';
		if (typeof value === 'object') return formatMoney(value.amount, value.currency, entryFormats.money);
		if (kind === 'date-time' && typeof value === 'string') return formatMoment(value, entryFormats.moment);
		if (kind === 'date' && typeof value === 'string') return formatDay(value);
		return String(value);
	}

	// Filters: the first filter with up to five choices is a tab row; every other filter is a facet.
	const tabFilter = $derived(contract.list.filters.find((filter) => filterControlOf(filter.choices.length) === 'tabs'));
	const facetFilters = $derived(
		contract.list.filters.filter((filter) => filter !== tabFilter && filter.choices.length > 0),
	);
	const tabs = $derived<FilterTab[]>(
		tabFilter === undefined
			? []
			: [
					{ value: '', label: labels.all },
					...tabFilter.choices.map((choice) => ({ value: choice, label: choiceText(tabFilter.name, choice) })),
				],
	);
	const hasActiveFilters = $derived(Object.values(appliedFilters).some((value) => value !== null && value !== ''));

	function facetOptions(name: string, choices: readonly string[]): FacetOption[] {
		return choices.map((choice) => ({ value: choice, label: choiceText(name, choice) }));
	}

	function facetSelected(name: string): string[] {
		const value = appliedFilters[name];
		return value === null || value === undefined || value === '' ? [] : [value];
	}

	function resetFilters(): void {
		for (const filter of contract.list.filters) onFilter?.(filter.name, null);
	}

	// Columns: the kind fixes the cell; the first text column names the row and carries the link.
	const firstTextName = $derived(contract.columns.find((column) => column.kind === 'text')?.name);
	const columns = $derived<DataTableColumn<ListRow>[]>(
		contract.columns.map((column) => {
			const base = {
				id: column.name,
				header: labels.columns[column.name] ?? column.name,
				kind: column.kind,
				priority: listColumnPriorityOf(column.kind, column.name === firstTextName),
			};
			if (column.kind === 'status') {
				return {
					...base,
					accessor: (row: ListRow) => choiceText(column.name, rawText(row[column.name])),
					cell: statusCell,
				};
			}
			return { ...base, accessor: (row: ListRow) => cellText(column.kind, row[column.name]) };
		}),
	);

	// The moment zone is stated once above the table when the pattern says so.
	const dateTimeNames = $derived(contract.columns.filter((column) => column.kind === 'date-time').map((column) => column.name));
	const zone = $derived(
		entryFormats.moment === 'one-form-per-table-with-the-zone-stated-once'
			? momentZone(
					rows.flatMap((row) =>
						dateTimeNames.flatMap((name) => {
							const value = row[name];
							return typeof value === 'string' ? [value] : [];
						}),
					),
				)
			: null,
	);

	function copyFor(token: State): { title: string; description?: string } {
		return labels.states[token] ?? { title: labels.title };
	}

	function rowId(row: ListRow, index: number): string {
		const id = row[contract.list.identity];
		return typeof id === 'string' ? id : String(index);
	}
</script>

{#snippet statusCell(row: ListRow, columnId: string)}
	<StatusBadge
		label={choiceText(columnId, rawText(row[columnId]))}
		tone={labels.tones?.[columnId]?.[rawText(row[columnId])] ?? 'neutral'}
	/>
{/snippet}

{#snippet facets()}
	{#each facetFilters as filter (filter.name)}
		<FacetPopover
			title={labels.filters[filter.name] ?? filter.name}
			options={facetOptions(filter.name, filter.choices)}
			selected={facetSelected(filter.name)}
			onChange={(next) => onFilter?.(filter.name, next.at(-1) ?? null)}
		/>
	{/each}
{/snippet}

<div data-state={shown} class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		title={labels.title}
		description={labels.description}
		state={frameState}
		errorTitle={labels.states.error?.title}
		errorMessage={labels.states.error?.description ?? null}
		guardTitle={labels.states.forbidden?.title}
		guardDescription={labels.states.forbidden?.description}
	>
		{#snippet actions()}
			{#each commands as command (command.id)}
				<Button
					variant={command.primary ? 'default' : 'outline'}
					href={command.href}
					onclick={command.onclick}
					data-command={command.id}>{command.label}</Button
				>
			{/each}
		{/snippet}

		{#if shown === 'first-use'}
			<div data-region="results">
				<EmptyState kind="first-use" title={copyFor('first-use').title} description={copyFor('first-use').description} />
			</div>
		{:else}
			<Stack gap="group">
				<div data-region="toolbar">
					<TableToolbar
						showSearch={false}
						tabs={tabs.length > 0 ? tabs : undefined}
						activeTab={tabFilter === undefined ? '' : (appliedFilters[tabFilter.name] ?? '')}
						onTabChange={(value) => {
							if (tabFilter !== undefined) onFilter?.(tabFilter.name, value === '' ? null : value);
						}}
						tabsAriaLabel={tabFilter === undefined ? undefined : labels.filters[tabFilter.name]}
						hasActiveFilters={hasActiveFilters}
						onReset={resetFilters}
						filters={facetFilters.length > 0 ? facets : undefined}
						resultCountText={labels.count(total)}
					/>
				</div>
				<div data-region="results">
					<Stack gap="group">
						{#if summary !== undefined}
							<div data-region="summary">{@render summary()}</div>
						{/if}
						{#if zone !== null}
							<p class="text-sm text-muted-foreground">{labels.zone(zone)}</p>
						{/if}
						{#if shown === 'no-results'}
							<EmptyState kind="no-results" title={copyFor('no-results').title} description={copyFor('no-results').description} />
						{:else}
							<DataTable
								rows={shown === 'loading' ? [] : rows}
								{columns}
								loading={shown === 'loading'}
								caption={labels.title}
								getRowId={rowId}
								{rowHref}
								emptyTitle={copyFor('no-results').title}
								emptyDescription={copyFor('no-results').description}
							/>
						{/if}
					</Stack>
				</div>
				{#if bulkBar !== undefined}
					<div data-region="bulk-bar">{@render bulkBar()}</div>
				{/if}
				{#if showsPager(total, pageSize)}
					<div data-region="pager">
						<PaginationBar
							{pageIndex}
							{pageSize}
							totalCount={total}
							onPageChange={(next) => onPage?.(next)}
						/>
					</div>
				{/if}
			</Stack>
		{/if}
	</PageFrame>
	{#if detailDrawer !== undefined}
		{@render detailDrawer()}
	{/if}
</div>
