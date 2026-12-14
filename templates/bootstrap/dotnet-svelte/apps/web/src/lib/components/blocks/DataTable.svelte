<script lang="ts" generics="T">
  import ArrowDown from '@lucide/svelte/icons/arrow-down';
  import ArrowUp from '@lucide/svelte/icons/arrow-up';
  import ChevronDown from '@lucide/svelte/icons/chevron-down';
  import ChevronRight from '@lucide/svelte/icons/chevron-right';
  import ChevronsUpDown from '@lucide/svelte/icons/chevrons-up-down';
  import Inbox from '@lucide/svelte/icons/inbox';
  import LoaderCircle from '@lucide/svelte/icons/loader-circle';
  import MoreHorizontal from '@lucide/svelte/icons/ellipsis';
  import TriangleAlert from '@lucide/svelte/icons/triangle-alert';
  import { SvelteMap, SvelteSet } from 'svelte/reactivity';
  import {
    columnKindCellClass,
    columnPriorityClass,
    columnTruncates,
    columnVisibilityPriority,
    defaultHiddenColumnIds,
    formatCellText,
    isSummableColumnKind,
    rowActionMode,
    rowSelectLabel,
    sortTableRows,
    type DataTableColumn,
    type DataTableDensity,
    type DataTableGroup,
    type DataTableRowAction,
    type DataTableRowActionMode,
    type DataTableSortState,
    type DataTableSummaryCell,
    type DataTableSurface,
  } from './table-helpers.js';
  import { cn } from '#lib/utils.js';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as Checkbox from '#lib/components/ui/checkbox/index.js';
  import * as DropdownMenu from '#lib/components/ui/dropdown-menu/index.js';
  import * as Empty from '#lib/components/ui/empty/index.js';
  import * as Table from '#lib/components/ui/table/index.js';
  import { Skeleton } from '#lib/components/ui/skeleton/index.js';
  import type { Snippet } from 'svelte';

  interface RowEntry {
    row: T;
    index: number;
  }

  interface DisplayGroup {
    key: string;
    label: string;
    subtotalText?: string | undefined;
    entries: RowEntry[];
  }

  let {
    rows,
    columns,
    getRowId = undefined,
    rowHref = undefined,
    onRowClick = undefined,
    rowActions = undefined,
    selectable = false,
    selectedIds = $bindable<string[]>([]),
    bulkBar = undefined,
    selectionBar = undefined,
    maxHeight = undefined,
    footerRule = undefined,
    emptyMode = 'no-data',
    onClearFilters = undefined,
    clearFiltersLabel = 'Clear filters',
    countText = undefined,
    hasMore = false,
    loadingMore = false,
    onLoadMore = undefined,
    loadMoreLabel = 'Load more',
    loading = false,
    skeletonRows = 5,
    emptyTitle = 'Nothing here yet',
    emptyDescription = undefined,
    emptyAction = undefined,
    caption = undefined,
    actionsLabel = 'Row actions',
    selectAllLabel = 'Select all rows',
    selectRowLabel = 'Select row',
    class: className = '',
    surface = 'ledger',
    density = 'default',
    sorting = undefined,
    onSortChange = undefined,
    groups = undefined,
    summaryCells = undefined,
    summaryLabel = 'Total',
    expandableRow = undefined,
    toolbar = undefined,
    footer = undefined,
    loadingLabel = 'Loading',
    expandLabel = 'Expand row',
    collapseLabel = 'Collapse row',
    hiddenColumns = undefined,
    error = null,
    onRetry = undefined,
    retryLabel = 'Retry',
  }: {
    rows: readonly T[];
    columns: readonly DataTableColumn<T>[];
    getRowId?: ((row: T, index: number) => string) | undefined;
    rowHref?: ((row: T) => string | null | undefined) | undefined;
    onRowClick?: ((row: T) => void) | undefined;
    rowActions?: ((row: T) => readonly DataTableRowAction[]) | undefined;
    selectable?: boolean | undefined;
    selectedIds?: string[] | undefined;
    bulkBar?: Snippet<[string[], () => void]> | undefined;
    selectionBar?: Snippet<[string[], () => void]> | undefined;
    maxHeight?: string | undefined;
    footerRule?: 'single' | 'double' | undefined;
    emptyMode?: 'no-data' | 'no-match' | undefined;
    onClearFilters?: (() => void) | undefined;
    clearFiltersLabel?: string | undefined;
    countText?: string | undefined;
    hasMore?: boolean | undefined;
    loadingMore?: boolean | undefined;
    onLoadMore?: (() => void) | undefined;
    loadMoreLabel?: string | undefined;
    loading?: boolean | undefined;
    skeletonRows?: number | undefined;
    emptyTitle?: string | undefined;
    emptyDescription?: string | undefined;
    emptyAction?: Snippet | undefined;
    caption?: string | undefined;
    actionsLabel?: string | undefined;
    selectAllLabel?: string | undefined;
    selectRowLabel?: string | undefined;
    class?: string | undefined;
    surface?: DataTableSurface | undefined;
    density?: DataTableDensity | undefined;
    sorting?: readonly DataTableSortState[] | undefined;
    onSortChange?: ((next: DataTableSortState[]) => void) | undefined;
    groups?: readonly DataTableGroup<T>[] | undefined;
    summaryCells?: readonly DataTableSummaryCell[] | undefined;
    summaryLabel?: string | undefined;
    expandableRow?: Snippet<[T]> | undefined;
    toolbar?: Snippet | undefined;
    footer?: Snippet | undefined;
    loadingLabel?: string | undefined;
    expandLabel?: string | undefined;
    collapseLabel?: string | undefined;
    hiddenColumns?: readonly string[] | undefined;
    error?: string | null | undefined;
    onRetry?: (() => void) | undefined;
    retryLabel?: string | undefined;
  } = $props();

  const isControlled = $derived(onSortChange !== undefined);
  let localSorting = $state<DataTableSortState[] | null>(null);
  const effectiveSorting = $derived<DataTableSortState[]>(
    isControlled
      ? (sorting === undefined ? [] : [...sorting])
      : (localSorting ?? (sorting === undefined ? [] : [...sorting])),
  );

  let expandedIds = $state<string[]>([]);
  let collapsedGroupKeys = $state<string[]>([]);

  function readField(row: T, id: string): unknown {
    if (row === null || row === undefined) return undefined;
    if (typeof row !== 'object' && typeof row !== 'function') return undefined;
    return Reflect.get(row, id);
  }

  function defaultField(row: T, id: string): string | number | null | undefined {
    const value: unknown = readField(row, id);
    if (typeof value === 'string' || typeof value === 'number') return value;
    return null;
  }

  function defaultRowId(row: T, index: number): string {
    const raw: unknown = readField(row, 'id');
    if (typeof raw === 'string' || typeof raw === 'number') return String(raw);
    return `row-${index}`;
  }

  function resolveRowId(row: T, index: number): string {
    if (getRowId !== undefined) return getRowId(row, index);
    return defaultRowId(row, index);
  }

  function withOriginalIndices(
    source: readonly T[],
    sorted: readonly T[],
  ): RowEntry[] {
    const queues = new SvelteMap<unknown, number[]>();
    source.forEach((row, index) => {
      const queue = queues.get(row);
      if (queue === undefined) queues.set(row, [index]);
      else queue.push(index);
    });
    return sorted.map((row) => {
      const index = queues.get(row)?.shift() ?? 0;
      return { row, index };
    });
  }

  function sortEntries(source: readonly T[]): RowEntry[] {
    if (isControlled || effectiveSorting.length === 0) {
      return source.map((row, index) => ({ row, index }));
    }
    return withOriginalIndices(
      source,
      sortTableRows(source, columns, effectiveSorting),
    );
  }

  const flatEntries = $derived(sortEntries(rows));

  const displayGroups = $derived.by<DisplayGroup[] | undefined>(() => {
    if (groups === undefined) return undefined;
    let offset = 0;
    return groups.map((group) => {
      const localEntries = sortEntries(group.rows);
      const entries = localEntries.map((entry) => ({
        row: entry.row,
        index: offset + entry.index,
      }));
      offset += group.rows.length;
      return {
        key: group.key,
        label: group.label,
        subtotalText: group.subtotalText,
        entries,
      };
    });
  });

  const selectionEntries = $derived.by<RowEntry[]>(() => {
    if (groups === undefined) return rows.map((row, index) => ({ row, index }));
    const entries: RowEntry[] = [];
    let offset = 0;
    for (const group of groups) {
      group.rows.forEach((row, index) => {
        entries.push({ row, index: offset + index });
      });
      offset += group.rows.length;
    }
    return entries;
  });

  const displayRowCount = $derived(
    displayGroups === undefined
      ? flatEntries.length
      : displayGroups.reduce((total, group) => total + group.entries.length, 0),
  );

  const hiddenColumnSet = $derived.by(() => {
    const requested = new SvelteSet(hiddenColumns ?? defaultHiddenColumnIds(columns));
    const effective = new SvelteSet<string>();
    for (const column of columns) {
      if (column.hideable !== false && requested.has(column.id)) effective.add(column.id);
    }
    if (columns.length > 0) {
      const unique: DataTableColumn<T>[] = [];
      const seen = new SvelteSet<string>();
      for (const column of columns) {
        if (!seen.has(column.id)) {
          seen.add(column.id);
          unique.push(column);
        }
      }
      const anyVisible = unique.some((column) => !effective.has(column.id));
      const first = unique[0];
      if (!anyVisible && first !== undefined) effective.delete(first.id);
    }
    return effective;
  });
  const visibleColumns = $derived(
    columns.filter((column) => !hiddenColumnSet.has(column.id)),
  );
  // The row link sits on the first text column, the row name. A table with no visible text column links its first column.
  const linkColumnId = $derived(
    (visibleColumns.find((column) => column.kind === 'text') ?? visibleColumns[0])?.id,
  );
  const selectedSet = $derived(new Set(selectedIds));
  const hasError = $derived(error !== null && error !== undefined && error !== '');

  const columnCount = $derived(
    visibleColumns.length +
      (selectable ? 1 : 0) +
      (rowActions === undefined ? 0 : 1) +
      (expandableRow === undefined ? 0 : 1),
  );

  const allSelected = $derived(
    selectable &&
      selectionEntries.length > 0 &&
      selectionEntries.every((entry) => selectedSet.has(resolveRowId(entry.row, entry.index))),
  );

  const hasPartialSelection = $derived(
    selectable &&
      !allSelected &&
      selectionEntries.some((entry) => selectedSet.has(resolveRowId(entry.row, entry.index))),
  );

  const summaryByColumn = $derived(
    new Map<string, string>(
      (summaryCells === undefined ? [] : summaryCells).map((cell) => [cell.columnId, cell.text]),
    ),
  );

  const hasSummaryFooter = $derived(
    !loading &&
      !hasError &&
      summaryCells !== undefined &&
      summaryCells.length > 0 &&
      displayRowCount > 0,
  );
  const hasMaxHeight = $derived(maxHeight !== undefined && maxHeight !== '');
  const effectiveFooterRule = $derived(
    footerRule ?? (surface === 'ledger' ? 'double' : 'single'),
  );
  const showClearFilters = $derived(
    emptyMode === 'no-match' && onClearFilters !== undefined,
  );
  const actionLists = $derived.by<DataTableRowAction[][]>(() => {
    if (rowActions === undefined) return [];
    const getActions = rowActions;
    const actionRows = groups === undefined ? rows : groups.flatMap((group) => group.rows);
    return actionRows.map((row) => [...getActions(row)]);
  });
  const actionControl = $derived<DataTableRowActionMode>(rowActionMode(actionLists));
  // Row height follows the density preset only. Cells carry no vertical padding,
  // so expand and select controls never change a row's height.
  const cellPadClass = 'py-0';
  const rowHeightClass = $derived(
    density === 'compact' ? 'h-10' : density === 'comfortable' ? 'h-14' : 'h-12',
  );
  const groupPadClass = $derived(density === 'compact' ? 'py-1.5' : 'py-2.5');
  const headClass = $derived(density === 'compact' ? 'h-8' : 'h-9');
  const tableTextClass = $derived(density === 'compact' ? 'text-xs' : 'text-sm');
  const surfaceClass = $derived(
    surface === 'framed'
      ? 'rounded-lg border border-border/80 bg-card overflow-hidden print:overflow-visible'
      : surface === 'plain'
        ? ''
        : 'border-y border-border/70',
  );
  const headerRowClass = $derived(
    surface === 'framed'
      ? 'border-border/70 bg-muted/20 hover:bg-muted/20'
      : 'border-border/80 bg-transparent hover:bg-transparent',
  );
  const headTextClass = 'text-xs font-medium text-muted-foreground';

  function clearSelection(): void {
    selectedIds = [];
  }

  function toggleRow(rowId: string, checked: boolean): void {
    if (checked && !selectedSet.has(rowId)) selectedIds = [...selectedIds, rowId];
    else if (!checked) selectedIds = selectedIds.filter((id) => id !== rowId);
  }

  function handleSelectAll(checked: boolean): void {
    if (checked) {
      selectedIds = selectionEntries.map((entry) => resolveRowId(entry.row, entry.index));
    } else {
      clearSelection();
    }
  }

  function toggleSort(columnId: string): void {
    const current = effectiveSorting.find((entry) => entry.id === columnId);
    let next: DataTableSortState[];
    if (current === undefined) next = [{ id: columnId, desc: false }];
    else if (current.desc === false) next = [{ id: columnId, desc: true }];
    else next = [];
    if (isControlled) onSortChange?.(next);
    else localSorting = next;
  }

  function sortDirection(columnId: string): 'asc' | 'desc' | null {
    const current = effectiveSorting.find((entry) => entry.id === columnId);
    if (current === undefined) return null;
    return current.desc ? 'desc' : 'asc';
  }

  function toggleExpanded(rowId: string): void {
    expandedIds = expandedIds.includes(rowId)
      ? expandedIds.filter((id) => id !== rowId)
      : [...expandedIds, rowId];
  }

  function toggleGroupCollapsed(key: string): void {
    collapsedGroupKeys = collapsedGroupKeys.includes(key)
      ? collapsedGroupKeys.filter((entry) => entry !== key)
      : [...collapsedGroupKeys, key];
  }

  function handleRowClick(event: MouseEvent, row: T): void {
    if (onRowClick === undefined) return;
    const target = event.target;
    if (
      target instanceof Element &&
      target.closest(
        'a, button, input, select, textarea, [role="checkbox"], [role="menuitem"], [data-slot="checkbox"]',
      ) !== null
    ) {
      return;
    }
    onRowClick(row);
  }
</script>

{#snippet cellText(column: DataTableColumn<T>, row: T)}
  {@const text = formatCellText(
    column.accessor === undefined ? defaultField(row, column.id) : column.accessor(row),
  )}
  {#if column.wrap === true}
    <span class="break-words [overflow-wrap:anywhere]">{text}</span>
  {:else if columnTruncates(column)}
    <span class="block max-w-full @md:max-w-[18rem] truncate" title={text}>{text}</span>
  {:else}
    {text}
  {/if}
{/snippet}

{#snippet dataRow(entry: RowEntry)}
  {@const rowId = resolveRowId(entry.row, entry.index)}
  {@const actions = rowActions === undefined ? [] : rowActions(entry.row)}
  {@const linkHref = rowHref === undefined ? undefined : rowHref(entry.row)}
  {@const rowLinked = linkHref !== null && linkHref !== undefined}
  {@const expanded = expandedIds.includes(rowId)}
  {@const firstVisibleColumn = visibleColumns[0]}
  {@const firstColumnText =
    firstVisibleColumn === undefined
      ? ''
      : formatCellText(
          firstVisibleColumn.accessor === undefined
            ? defaultField(entry.row, firstVisibleColumn.id)
            : firstVisibleColumn.accessor(entry.row),
        )}
  {@const rowActionLabel = `${actionsLabel}: ${firstColumnText !== '' ? firstColumnText : rowId}`}
  <Table.Row
    data-state={selectedSet.has(rowId) ? 'selected' : undefined}
    class={cn(
      rowHeightClass,
      'border-border/60 print:break-inside-avoid hover:bg-muted/35 data-[state=selected]:bg-muted/55',
      onRowClick !== undefined && 'cursor-pointer',
      rowLinked && 'relative',
    )}
    onclick={onRowClick === undefined
      ? undefined
      : (event: MouseEvent) => handleRowClick(event, entry.row)}
  >
    {#if expandableRow !== undefined}
      <Table.Cell class={cn('w-14 px-1 @md:w-11', cellPadClass, rowLinked && 'relative z-10')}>
        <button
          type="button"
          class="text-muted-foreground hover:text-foreground focus-visible:ring-ring focus-visible:outline-none focus-visible:ring-2 inline-flex min-h-10 min-w-10 items-center justify-center rounded-sm transition-colors motion-reduce:transition-none @md:min-h-7 @md:min-w-7"
          aria-expanded={expanded}
          aria-label={expanded ? collapseLabel : expandLabel}
          onclick={() => toggleExpanded(rowId)}
        >
          {#if expanded}
            <ChevronDown class="size-3.5" aria-hidden="true" />
          {:else}
            <ChevronRight class="size-3.5" aria-hidden="true" />
          {/if}
        </button>
      </Table.Cell>
    {/if}
    {#if selectable}
      <Table.Cell class={cn(cellPadClass, 'print:hidden', rowLinked && 'relative z-10')}>
        <label class="flex min-h-11 min-w-11 cursor-pointer items-center justify-center @md:min-h-6 @md:min-w-6">
          <Checkbox.Root
            class="min-h-6 min-w-6"
            checked={selectedSet.has(rowId)}
            onCheckedChange={(checked) => toggleRow(rowId, checked)}
            aria-label={rowSelectLabel(selectRowLabel, firstColumnText, rowId)}
          />
        </label>
      </Table.Cell>
    {/if}
    {#each visibleColumns as column (column.id)}
      {@const kindClass = columnKindCellClass(column.kind)}
      <Table.Cell
        class={cn(
          cellPadClass,
          columnPriorityClass(columnVisibilityPriority(column)),
          kindClass,
          kindClass !== '' ? 'text-foreground' : undefined,
          column.wrap === true ? 'whitespace-normal' : undefined,
          column.cellClass,
          // The row name takes the width the other columns leave, and shrinks to fit a narrow container.
          column.id === linkColumnId && columnTruncates(column) ? 'w-full max-w-0' : undefined,
        )}
      >
        {#if column.id === linkColumnId && rowLinked}
          {#if column.cell !== undefined}
            <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
            <a
              href={linkHref}
              class="block hover:underline after:absolute after:inset-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
            >
              {@render column.cell(entry.row, column.id)}
            </a>
          {:else}
            <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
            <a
              href={linkHref}
              class="block min-w-0 font-medium hover:underline after:absolute after:inset-0 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
            >
              {@render cellText(column, entry.row)}
            </a>
          {/if}
        {:else if column.cell !== undefined}
          {@render column.cell(entry.row, column.id)}
        {:else}
          {@render cellText(column, entry.row)}
        {/if}
      </Table.Cell>
    {/each}
    {#if rowActions !== undefined}
      <Table.Cell class={cn('w-auto text-end print:hidden', cellPadClass, rowLinked && 'relative z-10')}>
        {#if actionControl === 'inline'}
          <div class="flex items-center justify-end gap-1">
            {#each actions as action, actionIndex (actionIndex)}
              {@const Icon = action.icon}
              {@const destructiveClass =
                action.destructive === true
                  ? 'text-destructive hover:bg-destructive/10 hover:text-destructive'
                  : undefined}
              {#if Icon !== undefined}
                <Button.Root
                  variant="ghost"
                  size="icon-sm"
                  class={cn('min-h-11 min-w-11 @md:min-h-7 @md:min-w-7', destructiveClass)}
                  aria-label={action.label}
                  href={action.href}
                  disabled={action.disabled}
                  onclick={action.onSelect === undefined
                    ? undefined
                    : () => action.onSelect?.()}
                >
                  <Icon class="size-4" aria-hidden="true" />
                </Button.Root>
              {:else}
                <Button.Root
                  variant="ghost"
                  size="sm"
                  class={destructiveClass}
                  href={action.href}
                  disabled={action.disabled}
                  onclick={action.onSelect === undefined
                    ? undefined
                    : () => action.onSelect?.()}
                >
                  {action.label}
                </Button.Root>
              {/if}
            {/each}
          </div>
        {:else if actions.length > 0}
          <DropdownMenu.Root>
            <DropdownMenu.Trigger
              class={cn(Button.buttonVariants({ variant: 'ghost', size: 'icon-sm' }))}
              aria-label={rowActionLabel}
            >
              <MoreHorizontal class="size-4" aria-hidden="true" />
            </DropdownMenu.Trigger>
            <DropdownMenu.Content align="end">
              {#each actions as action, actionIndex (actionIndex)}
                <DropdownMenu.Item
                  variant={action.destructive ? 'destructive' : 'default'}
                  disabled={action.disabled}
                  onclick={action.onSelect === undefined
                    ? undefined
                    : () => action.onSelect?.()}
                >
                  {#if action.href !== undefined}
                    <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
                    <a href={action.href}>{action.label}</a>
                  {:else}
                    {action.label}
                  {/if}
                </DropdownMenu.Item>
              {/each}
            </DropdownMenu.Content>
          </DropdownMenu.Root>
        {/if}
      </Table.Cell>
    {/if}
  </Table.Row>
  {#if expanded && expandableRow !== undefined}
    <Table.Row class="bg-muted/20 hover:bg-muted/20">
      <Table.Cell colspan={columnCount} class={cn('px-4 whitespace-normal', cellPadClass)}>
        {@render expandableRow(entry.row)}
      </Table.Cell>
    </Table.Row>
  {/if}
{/snippet}

<div class={cn('@container w-full min-w-0', className)}>
  {#if selectable && bulkBar !== undefined && selectedIds.length > 0}
    <div class="print:hidden">
      {@render bulkBar(selectedIds, clearSelection)}
    </div>
  {/if}
  {#if selectable && selectionBar !== undefined && selectedIds.length > 0}
    <div class="print:hidden">
      {@render selectionBar(selectedIds, clearSelection)}
    </div>
  {/if}
  {#if toolbar !== undefined}
    <div class="mb-3 flex flex-wrap items-center gap-2 print:hidden">
      {@render toolbar()}
    </div>
  {/if}
  <div class={surfaceClass}>
    <!-- Keyboard-scrollable region required by WCAG scrollable-region-focusable -->
    <!-- svelte-ignore a11y_no_noninteractive_tabindex -->
    <div
      class={cn(
        'relative overflow-x-auto print:overflow-visible focus-visible:ring-ring focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset',
        hasMaxHeight ? 'overflow-y-auto' : 'overflow-y-hidden',
      )}
      data-scroll-region={hasMaxHeight ? '' : undefined}
      style={hasMaxHeight ? `max-height: ${maxHeight}` : undefined}
      role="region"
      aria-label={caption ?? 'Data table'}
      aria-busy={loading ? true : undefined}
      tabindex="0"
    >
    {#if loading}
      <span class="sr-only" role="status">{loadingLabel}</span>
    {/if}
    <table
      data-slot="table"
      class={cn(
        'w-full caption-bottom',
        tableTextClass,
        hasSummaryFooter ? undefined : '[&_tr:last-child]:border-0',
      )}
    >
      {#if caption !== undefined}
        <Table.Caption class="sr-only">{caption}</Table.Caption>
      {/if}
      <Table.Header
        class={cn(
          'print:table-header-group',
          hasMaxHeight && '[&_th]:sticky [&_th]:top-0 [&_th]:z-10 [&_th]:bg-background',
        )}
      >
        <Table.Row class={headerRowClass}>
          {#if expandableRow !== undefined}
            <Table.Head class={cn('w-14 px-1 @md:w-11', headClass, headTextClass)}>
              <span class="sr-only">{expandLabel}</span>
            </Table.Head>
          {/if}
          {#if selectable}
            <Table.Head class={cn(headClass, headTextClass, 'print:hidden')}>
              <label class="flex min-h-11 min-w-11 cursor-pointer items-center justify-center @md:min-h-6 @md:min-w-6">
                <Checkbox.Root
                  class="min-h-6 min-w-6"
                  checked={allSelected}
                  indeterminate={hasPartialSelection}
                  onCheckedChange={handleSelectAll}
                  aria-label={selectAllLabel}
                />
              </label>
            </Table.Head>
          {/if}
          {#each visibleColumns as column (column.id)}
            {@const direction = sortDirection(column.id)}
            <Table.Head
              class={cn(
                headClass,
                headTextClass,
                columnPriorityClass(columnVisibilityPriority(column)),
                columnKindCellClass(column.kind),
                column.headerClass,
              )}
              aria-sort={column.sortable === true
                ? direction === 'asc'
                  ? 'ascending'
                  : direction === 'desc'
                    ? 'descending'
                    : 'none'
                : undefined}
            >
              {#if column.sortable === true}
                <button
                  type="button"
                  class={cn(
                    'group inline-flex min-h-6 items-center gap-1 rounded-sm font-medium transition-colors hover:text-foreground focus-visible:ring-ring focus-visible:outline-none focus-visible:ring-2',
                    isSummableColumnKind(column.kind) && 'ms-auto flex-row-reverse',
                    direction !== null && 'text-foreground',
                  )}
                  onclick={() => toggleSort(column.id)}
                >
                  <span>{column.header}</span>
                  {#if direction === 'asc'}
                    <ArrowUp class="text-primary size-3.5" aria-hidden="true" />
                  {:else if direction === 'desc'}
                    <ArrowDown class="text-primary size-3.5" aria-hidden="true" />
                  {:else}
                    <ChevronsUpDown
                      class="size-3.5 opacity-30 transition-opacity group-hover:opacity-85 group-focus-visible:opacity-85"
                      aria-hidden="true"
                    />
                  {/if}
                </button>
              {:else}
                {column.header}
              {/if}
            </Table.Head>
          {/each}
          {#if rowActions !== undefined}
            <Table.Head class={cn(headClass, headTextClass, 'print:hidden')}>
              <span class="sr-only">{actionsLabel}</span>
            </Table.Head>
          {/if}
        </Table.Row>
      </Table.Header>
      <Table.Body>
        {#if loading}
          {#each Array.from({ length: skeletonRows }, (_, index) => index) as skeletonIndex (skeletonIndex)}
            <Table.Row class={rowHeightClass}>
              {#if expandableRow !== undefined}
                <Table.Cell class={cn('w-14 px-1 @md:w-11', cellPadClass)}><Skeleton class="h-4 w-4" /></Table.Cell>
              {/if}
              {#if selectable}
                <Table.Cell class={cellPadClass}><Skeleton class="h-4 w-4" /></Table.Cell>
              {/if}
              {#each visibleColumns as column (column.id)}
                {@const kindClass = columnKindCellClass(column.kind)}
                <Table.Cell
                  class={cn(
                    cellPadClass,
                    columnPriorityClass(columnVisibilityPriority(column)),
                    kindClass,
                  )}
                >
                  <Skeleton
                    class={kindClass !== '' ? 'ms-auto h-4 w-2/3' : 'h-4 w-full'}
                  />
                </Table.Cell>
              {/each}
              {#if rowActions !== undefined}
                <Table.Cell class={cellPadClass}><Skeleton class="h-4 w-8" /></Table.Cell>
              {/if}
            </Table.Row>
          {/each}
        {:else if hasError}
          <Table.Row>
            <Table.Cell colspan={columnCount} class="py-10">
              <Empty.Root role="alert">
                <Empty.Header>
                  <Empty.Media variant="icon">
                    <TriangleAlert class="size-4" aria-hidden="true" />
                  </Empty.Media>
                  <Empty.Title>{error}</Empty.Title>
                </Empty.Header>
                {#if onRetry !== undefined}
                  <Empty.Content>
                    <Button.Root variant="outline" size="sm" onclick={() => onRetry?.()}>
                      {retryLabel}
                    </Button.Root>
                  </Empty.Content>
                {/if}
              </Empty.Root>
            </Table.Cell>
          </Table.Row>
        {:else if displayRowCount === 0}
          <Table.Row>
            <Table.Cell colspan={columnCount} class="py-10">
              <Empty.Root>
                <Empty.Header>
                  <Empty.Media variant="icon">
                    <Inbox class="size-4" aria-hidden="true" />
                  </Empty.Media>
                  <Empty.Title>{emptyTitle}</Empty.Title>
                  {#if emptyDescription !== undefined}
                    <Empty.Description>{emptyDescription}</Empty.Description>
                  {/if}
                </Empty.Header>
                {#if emptyAction !== undefined || showClearFilters}
                  <Empty.Content>
                    <div class="flex flex-wrap items-center justify-center gap-2">
                      {#if emptyAction !== undefined}
                        {@render emptyAction()}
                      {/if}
                      {#if showClearFilters}
                        <Button.Root
                          variant="outline"
                          size="sm"
                          onclick={() => onClearFilters?.()}
                        >
                          {clearFiltersLabel}
                        </Button.Root>
                      {/if}
                    </div>
                  </Empty.Content>
                {/if}
              </Empty.Root>
            </Table.Cell>
          </Table.Row>
        {:else if displayGroups !== undefined}
          {#each displayGroups as group (group.key)}
            {@const collapsed = collapsedGroupKeys.includes(group.key)}
            <Table.Row class="bg-muted/30 hover:bg-muted/45 border-border/60">
              <Table.Cell colspan={columnCount} class="p-0">
                <button
                  type="button"
                  class={cn(
                    'flex w-full items-center justify-between gap-3 px-3 text-start hover:bg-muted/50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset',
                    groupPadClass,
                  )}
                  aria-expanded={!collapsed}
                  onclick={() => toggleGroupCollapsed(group.key)}
                >
                  <span class="flex min-w-0 flex-1 items-center gap-2">
                    {#if collapsed}
                      <ChevronRight class="text-muted-foreground size-3.5" aria-hidden="true" />
                    {:else}
                      <ChevronDown class="text-muted-foreground size-3.5" aria-hidden="true" />
                    {/if}
                    <span class="min-w-0 flex-1 break-words text-xs font-semibold">{group.label}</span>
                    <span class="text-muted-foreground text-xs tabular-nums">{group.entries.length}</span>
                  </span>
                  {#if group.subtotalText !== undefined}
                    <span class="shrink-0 text-end text-xs font-medium tabular-nums">{group.subtotalText}</span>
                  {/if}
                </button>
              </Table.Cell>
            </Table.Row>
            {#if !collapsed}
              {#each group.entries as entry (resolveRowId(entry.row, entry.index))}
                {@render dataRow(entry)}
              {/each}
            {/if}
          {/each}
        {:else}
          {#each flatEntries as entry (resolveRowId(entry.row, entry.index))}
            {@render dataRow(entry)}
          {/each}
        {/if}
      </Table.Body>
      {#if hasSummaryFooter}
        <Table.Footer
          data-footer-rule={effectiveFooterRule}
          class={cn(effectiveFooterRule === 'double' && 'border-t-0')}
        >
          <Table.Row
            class={cn(
              'border-border/70 bg-muted/25 hover:bg-muted/25 font-medium',
              effectiveFooterRule === 'double' && 'border-t-4 border-double',
            )}
          >
            {#if expandableRow !== undefined}
              <Table.Cell class={cn('w-14 px-1 @md:w-11', cellPadClass)}></Table.Cell>
            {/if}
            {#if selectable}
              <Table.Cell class={cellPadClass}></Table.Cell>
            {/if}
            {#each visibleColumns as column, columnIndex (column.id)}
              {@const summaryText = summaryByColumn.get(column.id)}
              <Table.Cell
                class={cn(
                  cellPadClass,
                  columnPriorityClass(columnVisibilityPriority(column)),
                  columnKindCellClass(column.kind),
                  column.cellClass,
                )}
              >
                {#if summaryText !== undefined}
                  {summaryText}
                {:else if columnIndex === 0}
                  {summaryLabel}
                {/if}
              </Table.Cell>
            {/each}
            {#if rowActions !== undefined}
              <Table.Cell class={cellPadClass}></Table.Cell>
            {/if}
          </Table.Row>
        </Table.Footer>
      {/if}
    </table>
    </div>
  </div>
  {#if countText !== undefined}
    <p class="mt-2 text-sm text-muted-foreground tabular-nums">{countText}</p>
  {/if}
  {#if footer !== undefined}
    <div class="mt-3">
      {@render footer()}
    </div>
  {/if}
  {#if !loading && hasMore}
    <div class="mt-3 flex justify-center print:hidden">
      <Button.Root variant="outline" size="sm" disabled={loadingMore} onclick={() => onLoadMore?.()}>
        {#if loadingMore}
          <LoaderCircle class="animate-spin motion-reduce:animate-none" aria-hidden="true" />
        {/if}
        {loadMoreLabel}
      </Button.Root>
    </div>
  {/if}
</div>
