<script lang="ts" generics="T">
  import {
    createTable,
    getCoreRowModel,
    getSortedRowModel,
    type ColumnDef,
    type SortingState,
  } from '@tanstack/table-core';
  import ArrowDown from '@lucide/svelte/icons/arrow-down';
  import ArrowUp from '@lucide/svelte/icons/arrow-up';
  import ArrowUpDown from '@lucide/svelte/icons/arrow-up-down';
  import Inbox from '@lucide/svelte/icons/inbox';
  import LoaderCircle from '@lucide/svelte/icons/loader-circle';
  import MoreHorizontal from '@lucide/svelte/icons/more-horizontal';
  import { cn } from '#lib/utils.js';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as Checkbox from '#lib/components/ui/checkbox/index.js';
  import * as DropdownMenu from '#lib/components/ui/dropdown-menu/index.js';
  import * as Empty from '#lib/components/ui/empty/index.js';
  import * as Table from '#lib/components/ui/table/index.js';
  import { Skeleton } from '#lib/components/ui/skeleton/index.js';
  import {
    formatCellText,
    type DataTableColumn,
    type DataTableRowAction,
  } from './table-helpers.js';
  import type { Snippet } from 'svelte';

  let {
    rows,
    columns,
    getRowId = undefined,
    rowHref = undefined,
    rowActions = undefined,
    selectable = false,
    selectedIds = $bindable<string[]>([]),
    bulkBar = undefined,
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
  }: {
    rows: readonly T[];
    columns: readonly DataTableColumn<T>[];
    getRowId?: ((row: T, index: number) => string) | undefined;
    rowHref?: ((row: T) => string | null | undefined) | undefined;
    rowActions?: ((row: T) => readonly DataTableRowAction[]) | undefined;
    selectable?: boolean | undefined;
    selectedIds?: string[] | undefined;
    bulkBar?: Snippet<[string[], () => void]> | undefined;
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
  } = $props();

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

  function cellSortValue(row: T, column: DataTableColumn<T>): string | number | null | undefined {
    if (column.sortValue !== undefined) return column.sortValue(row);
    if (column.accessor !== undefined) return column.accessor(row);
    return defaultField(row, column.id);
  }

  function compareCellValues(a: T, b: T, column: DataTableColumn<T>): number {
    const aValue = cellSortValue(a, column);
    const bValue = cellSortValue(b, column);
    if (aValue === null || aValue === undefined) return bValue === null || bValue === undefined ? 0 : 1;
    if (bValue === null || bValue === undefined) return -1;
    if (typeof aValue === 'number' && typeof bValue === 'number') return aValue - bValue;
    const aText = String(aValue);
    const bText = String(bValue);
    if (aText === bText) return 0;
    return aText < bText ? -1 : 1;
  }

  const columnDefs = $derived<ColumnDef<T, unknown>[]>(
    columns.map((column) => ({
      id: column.id,
      header: column.header,
      accessorFn: (row: T) => {
        if (column.accessor !== undefined) return column.accessor(row);
        return defaultField(row, column.id);
      },
      enableSorting: column.sortable === true,
      sortingFn: (rowA, rowB) => compareCellValues(rowA.original, rowB.original, column),
    })),
  );

  let sorting = $state<SortingState>([]);

  const table = $derived(
    createTable<T>({
      data: [...rows],
      columns: columnDefs,
      state: { sorting },
      onStateChange: () => {},
      renderFallbackValue: null,
      onSortingChange: (updater) => {
        sorting = typeof updater === 'function' ? updater(sorting) : updater;
      },
      getCoreRowModel: getCoreRowModel(),
      getSortedRowModel: getSortedRowModel(),
    }),
  );

  const sortedRows = $derived(table.getRowModel().rows);

  function defaultRowId(row: T, index: number): string {
    const raw: unknown = readField(row, 'id');
    if (typeof raw === 'string' || typeof raw === 'number') return String(raw);
    return `row-${index}`;
  }

  function resolveRowId(row: T, index: number): string {
    if (getRowId !== undefined) return getRowId(row, index);
    return defaultRowId(row, index);
  }

  const columnCount = $derived(
    columns.length + (selectable ? 1 : 0) + (rowActions === undefined ? 0 : 1),
  );

  const allSelected = $derived(
    selectable &&
      rows.length > 0 &&
      rows.every((row, index) => selectedIds.includes(resolveRowId(row, index))),
  );

  const hasPartialSelection = $derived(
    selectable &&
      !allSelected &&
      rows.some((row, index) => selectedIds.includes(resolveRowId(row, index))),
  );

  function clearSelection(): void {
    selectedIds = [];
  }

  function toggleRow(rowId: string, checked: boolean): void {
    if (checked && !selectedIds.includes(rowId)) selectedIds = [...selectedIds, rowId];
    else if (!checked) selectedIds = selectedIds.filter((id) => id !== rowId);
  }

  function handleSelectAll(checked: boolean): void {
    if (checked) selectedIds = rows.map((row, index) => resolveRowId(row, index));
    else clearSelection();
  }

  function toggleSort(columnId: string): void {
    const current = sorting.find((entry) => entry.id === columnId);
    if (current === undefined) sorting = [{ id: columnId, desc: false }];
    else if (current.desc === false) sorting = [{ id: columnId, desc: true }];
    else sorting = [];
  }

  function sortDirection(columnId: string): 'asc' | 'desc' | null {
    const current = sorting.find((entry) => entry.id === columnId);
    if (current === undefined) return null;
    return current.desc ? 'desc' : 'asc';
  }

  function isNumericColumn(column: DataTableColumn<T>): boolean {
    return column.numeric === true || column.align === 'right';
  }
</script>

<div class={cn('w-full min-w-0', className)}>
  {#if selectable && bulkBar !== undefined && selectedIds.length > 0}
    {@render bulkBar(selectedIds, clearSelection)}
  {/if}
  <!-- Keyboard-scrollable region required by WCAG scrollable-region-focusable -->
  <!-- svelte-ignore a11y_no_noninteractive_tabindex -->
  <div
    class="relative rounded-lg border bg-card overflow-x-auto"
    role="region"
    aria-label={caption ?? 'Data table'}
    tabindex="0"
  >
    <table data-slot="table" class="w-full caption-bottom text-sm">
      {#if caption !== undefined}
        <Table.Caption class="sr-only">{caption}</Table.Caption>
      {/if}
      <Table.Header>
        <Table.Row>
          {#if selectable}
            <Table.Head>
              <Checkbox.Root
                checked={allSelected}
                indeterminate={hasPartialSelection}
                onCheckedChange={handleSelectAll}
                aria-label={selectAllLabel}
              />
            </Table.Head>
          {/if}
          {#each columns as column (column.id)}
            {@const direction = sortDirection(column.id)}
            <Table.Head
              class={cn(isNumericColumn(column) ? 'text-right' : undefined, column.headerClass)}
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
                  class="inline-flex items-center gap-1 hover:text-foreground"
                  onclick={() => toggleSort(column.id)}
                >
                  <span>{column.header}</span>
                  {#if direction === 'asc'}
                    <ArrowUp class="size-3.5" aria-hidden="true" />
                  {:else if direction === 'desc'}
                    <ArrowDown class="size-3.5" aria-hidden="true" />
                  {:else}
                    <ArrowUpDown class="size-3.5 opacity-60" aria-hidden="true" />
                  {/if}
                </button>
              {:else}
                {column.header}
              {/if}
            </Table.Head>
          {/each}
          {#if rowActions !== undefined}
            <Table.Head>
              <span class="sr-only">{actionsLabel}</span>
            </Table.Head>
          {/if}
        </Table.Row>
      </Table.Header>
      <Table.Body>
        {#if loading}
          {#each Array.from({ length: skeletonRows }, (_, index) => index) as skeletonIndex (skeletonIndex)}
            <Table.Row>
              {#if selectable}
                <Table.Cell><Skeleton class="h-4 w-4" /></Table.Cell>
              {/if}
              {#each columns as column (column.id)}
                <Table.Cell>
                  <Skeleton class="h-4 w-full" />
                </Table.Cell>
              {/each}
              {#if rowActions !== undefined}
                <Table.Cell><Skeleton class="h-4 w-8" /></Table.Cell>
              {/if}
            </Table.Row>
          {/each}
        {:else if sortedRows.length === 0}
          <Table.Row>
            <Table.Cell colspan={columnCount} class="py-10">
              <div class="flex flex-col items-center gap-2 text-center">
                <Empty.Media variant="icon">
                  <Inbox class="size-4" aria-hidden="true" />
                </Empty.Media>
                <Empty.Title>{emptyTitle}</Empty.Title>
                {#if emptyDescription !== undefined}
                  <Empty.Description>{emptyDescription}</Empty.Description>
                {/if}
                {#if emptyAction !== undefined}
                  <Empty.Content>
                    {@render emptyAction()}
                  </Empty.Content>
                {/if}
              </div>
            </Table.Cell>
          </Table.Row>
        {:else}
          {#each sortedRows as row (resolveRowId(row.original, row.index))}
            {@const rowId = resolveRowId(row.original, row.index)}
            {@const actions = rowActions === undefined ? [] : rowActions(row.original)}
            {@const linkHref = rowHref === undefined ? undefined : rowHref(row.original)}
            <Table.Row data-state={selectedIds.includes(rowId) ? 'selected' : undefined}>
              {#if selectable}
                <Table.Cell>
                  <Checkbox.Root
                    checked={selectedIds.includes(rowId)}
                    onCheckedChange={(checked) => toggleRow(rowId, checked)}
                    aria-label={`${selectRowLabel} ${rowId}`}
                  />
                </Table.Cell>
              {/if}
              {#each columns as column, columnIndex (column.id)}
                <Table.Cell
                  class={cn(
                    isNumericColumn(column) ? 'text-right tabular-nums text-foreground' : undefined,
                    column.cellClass,
                  )}
                >
                  {#if columnIndex === 0 && linkHref !== null && linkHref !== undefined}
                    {#if column.cell !== undefined}
                      <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
                      <a href={linkHref} class="block hover:underline focus-visible:underline">
                        {@render column.cell(row.original)}
                      </a>
                    {:else}
                      <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
                      <a href={linkHref} class="font-medium hover:underline focus-visible:underline">
                        {formatCellText(
                          column.accessor === undefined
                            ? defaultField(row.original, column.id)
                            : column.accessor(row.original),
                        )}
                      </a>
                    {/if}
                  {:else if column.cell !== undefined}
                    {@render column.cell(row.original)}
                  {:else}
                    {formatCellText(
                      column.accessor === undefined
                        ? defaultField(row.original, column.id)
                        : column.accessor(row.original),
                    )}
                  {/if}
                </Table.Cell>
              {/each}
              {#if actions.length > 0}
                <Table.Cell class="w-10 text-right">
                  {#if actions.length === 1 && actions[0] !== undefined}
                    {@const action = actions[0]}
                    <Button.Root
                      variant="ghost"
                      size="sm"
                      class={action.destructive === true
                        ? 'text-destructive hover:bg-destructive/10 hover:text-destructive'
                        : undefined}
                      href={action.href}
                      disabled={action.disabled}
                      onclick={action.onSelect === undefined
                        ? undefined
                        : () => action.onSelect?.()}
                    >
                      {action.label}
                    </Button.Root>
                  {:else}
                    <DropdownMenu.Root>
                      <DropdownMenu.Trigger
                        class={cn(Button.buttonVariants({ variant: 'ghost', size: 'icon-sm' }))}
                        aria-label={actionsLabel}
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
          {/each}
        {/if}
      </Table.Body>
    </table>
  </div>
  {#if !loading && hasMore}
    <div class="mt-3 flex justify-center">
      <Button.Root variant="outline" size="sm" disabled={loadingMore} onclick={() => onLoadMore?.()}>
        {#if loadingMore}
          <LoaderCircle class="animate-spin" aria-hidden="true" />
        {/if}
        {loadMoreLabel}
      </Button.Root>
    </div>
  {/if}
</div>
