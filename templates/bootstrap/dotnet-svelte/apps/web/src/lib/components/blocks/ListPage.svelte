<script lang="ts" module>
	import type { DataTableColumnKind } from './table-helpers.js';
	import type { StatusTone } from './status-tone.js';
	import type { MomentPattern, MoneyPattern, TemplateValue } from './value-format.js';
	import type { ScreenFormField, TemplateCommand, TemplateState } from './template-helpers.js';

	export type ListRow = Record<string, TemplateValue>;

	// The part of a list screen contract the template reads. The generated contract
	// carries more fields; a structural subset is enough.
	export interface ListContract {
		columns: readonly { name: string; kind: DataTableColumnKind }[];
		list: {
			filters: readonly { name: string; choices: readonly string[] }[];
			// Every caller input of the list query, in record order, beside the choice filters.
			inputs?: readonly ScreenFormField[];
			identity: string;
			defaultLimit: number | null;
		};
	}

	export type RowFor<C extends ListContract> = Record<C['columns'][number]['name'], TemplateValue>;

	export type FilterFor<C extends ListContract> = C['list']['filters'][number]['name'];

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
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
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
		// Text of the retry button of the error state.
		retry?: string | undefined;
		zone: (zone: string) => string;
		states: Partial<Record<TemplateState, ListStateCopy>>;
	}

	// The labels of one list screen: the column header text carries exactly the
	// column keys of its contract, so a misspelled column key fails svelte-check.
	export interface ListPageLabelsFor<C extends ListContract> extends Omit<ListPageLabels, 'columns'> {
		columns: Record<C['columns'][number]['name'], string>;
	}
</script>

<script lang="ts" generics="C extends ListContract = ListContract">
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
	import { cellTextOf, tableZoneOf } from './value-format.js';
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
		onRetry = undefined,
		onPage = undefined,
		onLoadMore = undefined,
		hasMore = false,
		loadingMore = false,
		loadMoreLabel = 'Load more',
		searchValue = $bindable(''),
		onSearch = undefined,
		searchPlaceholder = undefined,
		search = undefined,
		guardActionHref = undefined,
		guardActionLabel = undefined,
		guardTitle = undefined,
		guardDescription = undefined,
		rowHref = undefined,
		summary = undefined,
		bulkBar = undefined,
		detailDrawer = undefined,
		class: className = '',
	}: {
		contract: C;
		entryFormats: ListEntryFormats;
		labels: ListPageLabelsFor<C>;
		rows: readonly RowFor<C>[];
		total: number;
		pageIndex?: number | undefined;
		appliedFilters?: Record<string, string | null> | undefined;
		state?: State | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		onFilter?: ((name: string, value: string | null) => void) | undefined;
		// Runs when the reader presses the retry button of the error state. No button is drawn without it.
		onRetry?: (() => void) | undefined;
		onPage?: ((pageIndex: number) => void) | undefined;
		// Cursor paging: when given, a load-more button replaces the offset pager.
		onLoadMore?: (() => void) | undefined;
		hasMore?: boolean | undefined;
		loadingMore?: boolean | undefined;
		loadMoreLabel?: string | undefined;
		searchValue?: string | undefined;
		onSearch?: ((value: string) => void) | undefined;
		searchPlaceholder?: string | undefined;
		search?: Snippet | undefined;
		guardActionHref?: string | undefined;
		guardActionLabel?: string | undefined;
		guardTitle?: string | undefined;
		guardDescription?: string | undefined;
		rowHref?: ((row: RowFor<C>) => string | null | undefined) | undefined;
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
	const frameState = $derived<PageFrameState>(
		shown === 'error' || shown === 'forbidden' || shown === 'signedOut' || shown === 'noBusiness'
			? shown
			: 'ready',
	);
	const guardCopy = $derived(
		shown === 'signedOut'
			? labels.states.signedOut
			: shown === 'noBusiness'
				? labels.states.noBusiness
				: labels.states.forbidden,
	);
	let notifiedSearch = searchValue;
	$effect(() => {
		if (onSearch !== undefined && searchValue !== notifiedSearch) {
			notifiedSearch = searchValue;
			onSearch(searchValue);
		}
	});
	const pageSize = $derived(contract.list.defaultLimit);

	function rawText(value: TemplateValue | undefined): string {
		if (value === null || value === undefined) return '';
		if (typeof value === 'object') return `${value.currency} ${value.amount}`;
		return String(value);
	}

	function choiceText(name: string, value: string): string {
		return labels.choices[name]?.[value] ?? value;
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
	// The identity column stays primary even as an id, and with no text column the first id column takes that place, so row links stay visible at phone width.
	const identityName = $derived(
		contract.columns.some((column) => column.name === contract.list.identity)
			? contract.list.identity
			: firstTextName === undefined
				? contract.columns.find((column) => column.kind === 'id')?.name
				: undefined,
	);
	const columns = $derived<DataTableColumn<RowFor<C>>[]>(
		contract.columns.map((column) => {
			const base = {
				id: column.name,
				header: labels.columns[column.name as C['columns'][number]['name']] ?? column.name,
				kind: column.kind,
				priority: listColumnPriorityOf(column.kind, column.name === firstTextName, column.name === identityName),
			};
			if (column.kind === 'status') {
				return {
					...base,
					accessor: (row: RowFor<C>) => choiceText(column.name, rawText(row[column.name as C['columns'][number]['name']])),
					cell: statusCell,
				};
			}
			return { ...base, accessor: (row: RowFor<C>) => cellTextOf(column.kind, row[column.name as C['columns'][number]['name']], entryFormats) };
		}),
	);

	// The moment zone is stated once above the table when the pattern says so.
	const dateTimeNames = $derived(contract.columns.filter((column) => column.kind === 'date-time').map((column) => column.name));
	const zone = $derived(tableZoneOf(rows, dateTimeNames, entryFormats.moment));

	function copyFor(token: State): { title: string; description?: string } {
		return labels.states[token] ?? { title: labels.title };
	}

	function rowId(row: RowFor<C>, index: number): string {
		const id = (row as ListRow)[contract.list.identity];
		return typeof id === 'string' ? id : String(index);
	}
</script>

{#snippet statusCell(row: RowFor<C>, columnId: string)}
	<StatusBadge
		label={choiceText(columnId, rawText((row as ListRow)[columnId]))}
		tone={labels.tones?.[columnId]?.[rawText((row as ListRow)[columnId])] ?? 'neutral'}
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
		documentTitle={labels.documentTitle}
		description={labels.description}
		state={frameState}
		errorTitle={labels.states.error?.title}
		errorMessage={labels.states.error?.description ?? null}
		{onRetry}
		retryLabel={labels.retry}
		guardTitle={guardTitle ?? guardCopy?.title}
		guardDescription={guardDescription ?? guardCopy?.description}
		guardActionHref={guardActionHref}
		guardActionLabel={guardActionLabel}
	>
		{#snippet actions()}
			{#each commands as command (command.id)}
				<Button
					variant={command.primary ? 'default' : 'outline'}
					href={command.href}
					onclick={command.onclick}
					disabled={command.disabled}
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
					{#if search !== undefined}
						{@render search()}
					{/if}
					<TableToolbar
						bind:search={searchValue}
						searchPlaceholder={searchPlaceholder}
						showSearch={search === undefined && onSearch !== undefined}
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
				{#if onLoadMore !== undefined}
					{#if hasMore}
						<div data-region="pager" class="flex justify-center print:hidden">
							<Button variant="outline" onclick={() => onLoadMore?.()} disabled={loadingMore} data-command="load-more"
								>{loadMoreLabel}</Button
							>
						</div>
					{/if}
				{:else if pageSize !== null && showsPager(total, pageSize)}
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
