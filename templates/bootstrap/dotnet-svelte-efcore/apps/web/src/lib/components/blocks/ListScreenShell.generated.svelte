<!-- Written by litespec sync from the records. Edit the records, then run litespec sync. -->
<!-- @implements litespec/packs/svelte/ui-package#generate-shells-for-page-placed-crud-screens-only -->
<script lang="ts" module>
	import type { TemplateState } from '#lib/components/blocks/template-helpers.js';

	export interface TrailCrumb {
		label: string;
		href?: string | undefined;
	}

	export interface ScreenShellContext {
		canRender?: boolean | undefined;
		pageState?: TemplateState | undefined;
		error?: unknown;
		onRetry?: (() => void) | undefined;
		permissions?: readonly string[] | undefined;
	}

	export interface ListPagingProps {
		pageIndex?: number | undefined;
		pageSize?: number | null | undefined;
		hasMore?: boolean | undefined;
		loadingMore?: boolean | undefined;
		loadMoreLabel?: string | undefined;
		onPage?: ((pageIndex: number) => void) | undefined;
		onLoadMore?: (() => void) | undefined;
	}

	export interface ListSortingProps {
		columnId?: string | undefined;
		desc?: boolean | undefined;
		onSortChange?: ((columnId: string, desc: boolean) => void) | undefined;
	}

	export interface ListFacetEntry {
		name: string;
		label?: string | undefined;
		choices: readonly string[];
	}

	export interface ListExportOptions {
		label?: string | undefined;
		onExport?: (() => void) | undefined;
	}

	export type ScreenColumnPriority = 'primary' | 'secondary' | 'optional';

	export interface ScreenShellController {
		form?: unknown;
		fieldErrors?: Record<string, string> | undefined;
		errors?: Record<string, string> | undefined;
		refusal?: { field?: string; text: string } | undefined;
		refusalCode?: string | null | undefined;
		refusalCopy?: string | null | undefined;
		problem?: unknown;
		isSubmitting?: boolean | undefined;
		submit?: (() => void | Promise<void>) | undefined;
	}
</script>

<script lang="ts" generics="C extends ListContract = ListContract">
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import ListPage, {
		type ListContract,
		type ListEntryFormats,
		type ListPageLabelsFor,
		type RowFor
	} from '#lib/components/blocks/ListPage.svelte';
	import type { DataTableColumn } from '#lib/components/blocks/table-helpers.js';
	import {
		readForcedState,
		templateStates,
		type TemplateCommand
	} from '#lib/components/blocks/template-helpers.js';
	import { cn } from '#lib/utils.js';
	import { onMount, type Snippet } from 'svelte';

	const defaultEntryFormats: ListEntryFormats = {
		money: 'code-and-the-currency-s-own-decimals',
		moment: 'one-form-per-table-with-the-zone-stated-once'
	};

	let {
		contract,
		labels,
		screen = undefined,
		state: stateProp = undefined,
		error = undefined,
		onRetry = undefined,
		commands = [],
		backHref = undefined,
		trail = undefined,
		entryFormats = defaultEntryFormats,
		rows,
		total,
		rowKey = undefined,
		rowHref = undefined,
		columns = undefined,
		controllers = undefined,
		columnPriorities = undefined,
		paging = undefined,
		sorting = undefined,
		appliedFilters = {},
		onFilter = undefined,
		facets = undefined,
		searchValue = $bindable(''),
		onSearch = undefined,
		onClearFilters = undefined,
		exportable = false,
		compact = false,
		highlight = undefined,
		notice = undefined,
		headerActions = undefined,
		tabs = undefined,
		dialogs = undefined,
		cells = undefined,
		rowActions = undefined,
		bulkBar = undefined,
		summary = undefined,
		toolbarExtra = undefined,
		empty = undefined,
		detailDrawer = undefined,
		class: className = ''
	}: {
		contract: C;
		labels: ListPageLabelsFor<C>;
		screen?: ScreenShellContext | undefined;
		state?: TemplateState | undefined;
		error?: unknown;
		onRetry?: (() => void) | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		backHref?: string | undefined;
		trail?: readonly TrailCrumb[] | undefined;
		entryFormats?: ListEntryFormats | undefined;
		rows: readonly RowFor<C>[];
		total: number;
		rowKey?: ((row: RowFor<C>, index: number) => string) | undefined;
		rowHref?: ((row: RowFor<C>) => string | null | undefined) | undefined;
		columns?: readonly DataTableColumn<RowFor<C>>[] | undefined;
		controllers?: Record<string, ScreenShellController> | undefined;
		columnPriorities?: Record<string, ScreenColumnPriority> | undefined;
		paging?: ListPagingProps | undefined;
		sorting?: ListSortingProps | undefined;
		appliedFilters?: Record<string, string | null> | undefined;
		onFilter?: ((name: string, value: string | null) => void) | undefined;
		facets?: Snippet | readonly ListFacetEntry[] | undefined;
		searchValue?: string | undefined;
		onSearch?: ((value: string) => void) | undefined;
		onClearFilters?: (() => void) | undefined;
		exportable?: boolean | ListExportOptions | undefined;
		compact?: boolean | undefined;
		highlight?: ((row: RowFor<C>) => boolean) | string | undefined;
		notice?: Snippet | undefined;
		headerActions?: Snippet | undefined;
		tabs?: Snippet | undefined;
		dialogs?: Snippet | undefined;
		cells?: Snippet<[RowFor<C>, string]> | undefined;
		rowActions?: Snippet<[RowFor<C>]> | undefined;
		bulkBar?: Snippet | undefined;
		summary?: Snippet | undefined;
		toolbarExtra?: Snippet | undefined;
		empty?: Snippet | undefined;
		detailDrawer?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	const drawableStates = templateStates.filter((token) => token !== 'signedOut' && token !== 'noBusiness');
	let forced = $state<TemplateState | null>(null);
	onMount(() => {
		forced = readForcedState(drawableStates);
	});
	const effectiveState = $derived<TemplateState>(
		forced ?? (screen?.canRender === false ? 'forbidden' : stateProp ?? screen?.pageState ?? 'ready')
	);
	const effectiveError = $derived(error ?? screen?.error);
	const effectiveOnRetry = $derived(onRetry ?? screen?.onRetry);
	const problem = $derived(parseProblem(effectiveError));
	function parseProblem(value: unknown): { title: string; detail?: string | undefined; traceId?: string | undefined } | null {
		if (value === null || value === undefined) return null;
		if (typeof value === 'string') return { title: 'Something went wrong', detail: value };
		if (value instanceof Error) return { title: value.name || 'Something went wrong', detail: value.message };
		if (typeof value === 'object') {
			const record = value as Record<string, unknown>;
			const title = typeof record.title === 'string' && record.title.length > 0 ? record.title : typeof record.code === 'string' && record.code.length > 0 ? record.code : 'Something went wrong';
			const detail = typeof record.detail === 'string' ? record.detail : typeof record.message === 'string' ? record.message : undefined;
			const traceId = typeof record.traceId === 'string' ? record.traceId : undefined;
			return { title, detail, traceId };
		}
		return { title: 'Something went wrong' };
	}
	const listPageState = $derived<TemplateState>(
		effectiveState === 'empty'
			? (Object.values(appliedFilters).some((value) => value !== null && value !== '') ? 'no-results' : 'first-use')
			: effectiveState
	);
	const resolvedColumns = $derived(columns ?? contract.columns.map((column) => ({ id: column.name, header: labels.columns[column.name as C['columns'][number]['name']] ?? column.name, kind: column.kind, priority: columnPriorities?.[column.name] ?? 'primary' })));
	function columnPriorityClassOf(priority: DataTableColumn<RowFor<C>>['priority']): string {
		if (priority === 'secondary') return 'hidden @md:block';
		if (priority === 'optional') return 'hidden @3xl:block';
		return '';
	}
	const resolvedCommands = $derived<readonly TemplateCommand[]>([
		...commands,
		...(typeof exportable === 'object' && exportable !== null && exportable.onExport
			? [{ id: 'export', label: exportable.label ?? 'Export', onclick: exportable.onExport }]
			: []),
		...(controllers === undefined
			? []
			: Object.entries(controllers).flatMap(([commandId, ctrl]) =>
				ctrl.submit !== undefined && !commands.some((command) => command.id === commandId)
					? [{ id: commandId, label: commandId, onclick: () => ctrl.submit?.() }]
					: [])),
	]);
	const hasFilters = $derived(Object.values(appliedFilters).some((value) => value !== null && value !== ''));
	function resolveRowKey(row: RowFor<C>, index: number): string {
		if (rowKey !== undefined) return rowKey(row, index);
		const value = (row as Record<string, unknown>)[contract.list.identity];
		return typeof value === 'string' && value.length > 0 ? value : String(index);
	}
	const isHighlighted = (row: RowFor<C>): boolean =>
		typeof highlight === 'function' ? highlight(row) : typeof highlight === 'string' && highlight.length > 0 ? resolveRowKey(row, 0) === highlight : false;
	const resolvedLabels = $derived<ListPageLabelsFor<C>>({
		...labels,
		states: {
			...labels.states,
			...(problem !== null
				? { error: { title: labels.states.error?.title ?? problem.title, description: problem.detail ?? labels.states.error?.description } }
				: {})
		}
	});
</script>

<div
	data-shell="ListScreenShell"
	data-state={effectiveState}
	data-compact={compact ? 'true' : undefined}
	data-sort-column={sorting?.columnId}
	data-sort-desc={sorting?.desc ? 'true' : undefined}
	class={cn('@container flex w-full min-w-0 flex-col gap-4', className)}
>
	{#if (trail !== undefined && trail.length > 0) || backHref !== undefined || headerActions !== undefined}
		<div class="flex flex-wrap items-center justify-between gap-2">
			<div class="flex flex-wrap items-center gap-2">
				{#if backHref !== undefined}
					<Button variant="ghost" size="sm" href={backHref}>Back</Button>
				{/if}
				{#if trail !== undefined && trail.length > 0}
					<nav aria-label="Breadcrumb" data-region="trail" class="flex flex-wrap items-center gap-1.5 text-sm text-muted-foreground">
						{#each trail as crumb, index (crumb.label + ':' + index)}
							{#if index > 0}<span aria-hidden="true">/</span>{/if}
							{#if crumb.href !== undefined}
								<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
								<a href={crumb.href} class="hover:text-foreground hover:underline">{crumb.label}</a>
							{:else}
								<span class="font-medium text-foreground">{crumb.label}</span>
							{/if}
						{/each}
					</nav>
				{/if}
			</div>
			{#if headerActions !== undefined && effectiveState !== 'forbidden'}
				<div data-region="header-actions" class="flex flex-wrap items-center gap-2">{@render headerActions()}</div>
			{/if}
		</div>
	{/if}
	{#if notice !== undefined}
		<div data-region="notice">{@render notice()}</div>
	{/if}
	{#if tabs !== undefined}
		<div data-region="tabs">{@render tabs()}</div>
	{/if}
	{#if problem !== null && effectiveState !== 'error'}
		<Alert.Root variant="destructive" data-region="problem" data-slot="problem-alert">
			<Alert.Title>{problem.title}</Alert.Title>
			{#if problem.detail}
				<Alert.Description>
					{problem.detail}
					{#if problem.traceId}
						<span class="mt-1 block font-mono text-xs">Trace ID: {problem.traceId}</span>
					{/if}
				</Alert.Description>
			{/if}
			{#if effectiveOnRetry !== undefined}
				<div class="mt-2">
					<Button variant="outline" size="sm" onclick={effectiveOnRetry}>Try again</Button>
				</div>
			{/if}
		</Alert.Root>
	{/if}
	{#if effectiveState !== 'forbidden'}
		{#if typeof facets === 'function'}
			<div data-region="facets" class="flex flex-wrap items-center gap-2">{@render facets()}</div>
		{:else if Array.isArray(facets) && facets.length > 0}
			<div data-region="facets" class="flex flex-wrap items-center gap-2">
				{#each facets as facet (facet.name)}
					<span class="text-xs text-muted-foreground">{facet.label ?? labels.filters[facet.name] ?? facet.name}</span>
				{/each}
			</div>
		{/if}
		{#if toolbarExtra !== undefined || (onClearFilters !== undefined && hasFilters)}
			<div data-region="toolbar-extra" class="flex flex-wrap items-center justify-between gap-2">
				{#if toolbarExtra !== undefined}{@render toolbarExtra()}{/if}
				{#if onClearFilters !== undefined && hasFilters}
					<Button variant="ghost" size="sm" onclick={onClearFilters}>Clear filters</Button>
				{/if}
			</div>
		{/if}
	{/if}
	<ListPage
		{contract}
		{entryFormats}
		labels={resolvedLabels}
		{rows}
		{total}
		pageIndex={paging?.pageIndex ?? 0}
		onPage={paging?.onPage}
		onLoadMore={paging?.onLoadMore}
		hasMore={paging?.hasMore ?? false}
		loadingMore={paging?.loadingMore ?? false}
		loadMoreLabel={paging?.loadMoreLabel}
		{appliedFilters}
		{onFilter}
		bind:searchValue
		{onSearch}
		state={listPageState}
		commands={resolvedCommands}
		onRetry={effectiveOnRetry}
		{rowHref}
		{summary}
		{bulkBar}
		{detailDrawer}
	/>
	{#if empty !== undefined && (effectiveState === 'empty' || effectiveState === 'first-use' || effectiveState === 'no-results')}
		<div data-region="empty">{@render empty()}</div>
	{/if}
	{#if effectiveState === 'ready' && rows.length > 0 && (cells !== undefined || rowActions !== undefined)}
		<div data-region="row-slots" class="flex min-w-0 flex-col gap-2">
			{#each rows as row, index (resolveRowKey(row, index))}
				<div data-highlighted={isHighlighted(row) ? 'true' : undefined} class="flex min-w-0 flex-wrap items-center justify-between gap-2">
					{#if cells !== undefined}
						{#each resolvedColumns as col (col.id)}
							<div class={cn('min-w-0', columnPriorityClassOf(col.priority))}>{@render cells(row, col.id)}</div>
						{/each}
					{/if}
					{#if rowActions !== undefined}
						<div data-region="row-actions">{@render rowActions(row)}</div>
					{/if}
				</div>
			{/each}
		</div>
	{/if}
	{#if dialogs !== undefined}
		<div data-region="dialogs">{@render dialogs()}</div>
	{/if}
</div>
