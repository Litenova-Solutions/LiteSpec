<script lang="ts" generics="Row extends RowData">
  // The list page type of the LiteSpec shared UI package: the header, the
  // named filter presets, the filter row with the further filters behind one
  // toggle, the table or empty state, and the page window. The route passes
  // one list region per prop; it never passes layout. A column with a cell
  // snippet renders its own cell.
  import type { RowData } from "@tanstack/table-core";
  import type { Column, Command, FileUpload, Filter, Href, Label, LoadState } from "../types";
  import DataTable from "../data/data-table.svelte";
  import EmptyState from "../data/empty-state.svelte";
  import FilterBar from "../data/filter-bar.svelte";
  import Pagination from "../data/pagination.svelte";
  import Button from "../fields/button.svelte";
  import FileField from "../fields/file-field.svelte";
  import { uiLabels } from "../labels";

  type View = {
    key: string;
    label: Label;
    href: Href;
    active: boolean;
  };

  type Page = {
    index: number;
    size: number;
    total: number;
    href: (index: number) => Href;
  };

  type Props<Row> = {
    title: Label;
    description?: Label | undefined;
    primary?: Command | undefined;
    primaryUpload?: FileUpload | undefined;
    export?: Command | undefined;
    views?: View[] | undefined;
    filters?: Filter[] | undefined;
    moreFilters?: Filter[] | undefined;
    filterValues: Record<string, string | null>;
    onFilter: (key: string, value: string | null) => void;
    columns: Column<Row>[];
    rows: Row[];
    rowKey: (row: Row) => string;
    rowHref?: ((row: Row) => Href) | undefined;
    state: LoadState;
    empty: Label;
    errorText: Label;
    onRetry?: (() => void) | undefined;
    page?: Page | undefined;
  };

  let {
    title,
    description,
    primary,
    primaryUpload,
    export: exportCommand,
    views,
    filters,
    moreFilters,
    filterValues,
    onFilter,
    columns,
    rows,
    rowKey,
    rowHref,
    state: loadState,
    empty,
    errorText,
    onRetry,
    page,
  }: Props<Row> = $props();

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  const labels = uiLabels();

  // The further filters stay open while one of them holds a value, so a set
  // filter is never hidden.
  let moreOpen = $state(false);
  const moreSet = $derived(
    (moreFilters ?? []).some(
      (filter) =>
        (filterValues[filter.key] ?? null) !== null ||
        (filter.kind === "dateRange" && (filterValues[filter.toKey] ?? null) !== null),
    ),
  );
  const moreShown = $derived(moreOpen || moreSet);
  const moreId = $props.id();
  const primaryUploadId = `${moreId}-upload`;
</script>

<div data-page-type="ListPage" class="ui-page-regions grid w-full">
  <header class="grid gap-4">
    <div class="flex flex-wrap items-center justify-between gap-2">
      <h1 class="text-2xl font-medium">{title}</h1>
      <div class="flex flex-wrap items-center gap-2">
        {#if exportCommand}
          <Button
            label={exportCommand.label}
            href={exportCommand.href}
            onSelect={exportCommand.onSelect}
            tone={exportCommand.tone ?? "secondary"}
            disabled={exportCommand.disabled ?? false}
          />
        {/if}
        {#if primary && !primaryUpload}
          <Button
            label={primary.label}
            href={primary.href}
            onSelect={primary.onSelect}
            tone={primary.tone ?? "primary"}
            disabled={primary.disabled ?? false}
          />
        {/if}
      </div>
    </div>
    {#if description !== undefined && description !== ""}
      <p class="text-sm text-muted-foreground">{description}</p>
    {/if}
    {#if primaryUpload}
      <div
        data-surface="card"
        class="ui-card flex flex-wrap items-end justify-between gap-4 rounded-lg border border-border bg-card p-4 text-card-foreground"
      >
        <div class="min-w-0 flex-1">
          <FileField
            id={primaryUploadId}
            label={primaryUpload.label}
            dropPrompt={primaryUpload.dropPrompt}
            chosenLabel={primaryUpload.chosenLabel}
            onFiles={primaryUpload.onFiles}
            accept={primaryUpload.accept}
            multiple={primaryUpload.multiple ?? false}
            error={primaryUpload.error}
            disabled={primaryUpload.disabled ?? false}
          />
        </div>
        <Button
          label={primaryUpload.label}
          onSelect={primaryUpload.onSend}
          tone="primary"
          disabled={primaryUpload.disabled ?? false}
          pending={primaryUpload.pending ?? false}
        />
      </div>
    {/if}
  </header>
  {#if views !== undefined && views.length > 0}
    <nav aria-label={title} class="flex flex-wrap items-center gap-2">
      {#each views as view (view.key)}
        <a
          href={view.href}
          aria-current={view.active ? "page" : undefined}
          class="inline-flex h-8 items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring {view.active
            ? "bg-secondary text-secondary-foreground"
            : "text-muted-foreground hover:bg-secondary/80 hover:text-secondary-foreground"}"
        >
          {view.label}
        </a>
      {/each}
    </nav>
  {/if}
  {#if (filters !== undefined && filters.length > 0) || (moreFilters !== undefined && moreFilters.length > 0)}
    <div class="grid gap-2">
      <div class="flex flex-wrap items-end gap-2">
        {#if filters !== undefined && filters.length > 0}
          <FilterBar {filters} values={filterValues} {onFilter} />
        {/if}
        {#if moreFilters !== undefined && moreFilters.length > 0}
          <Button
            label={labels.moreFilters}
            onSelect={() => (moreOpen = !moreShown)}
            tone="secondary"
            expanded={moreShown}
            controls={moreId}
            disabled={moreSet}
          />
        {/if}
      </div>
      {#if moreFilters !== undefined && moreFilters.length > 0 && moreShown}
        <FilterBar id={moreId} filters={moreFilters} values={filterValues} {onFilter} />
      {/if}
    </div>
  {/if}
  {#if loadState === "loading"}
    <p role="status" class="py-6 text-sm text-muted-foreground">{labels.loading}</p>
  {:else if loadState === "error"}
    <div class="grid justify-items-center gap-4 px-4 py-6 text-center">
      <p role="alert" class="text-sm text-muted-foreground">{errorText}</p>
      {#if onRetry}
        <Button label={labels.retry} onSelect={onRetry} tone="secondary" />
      {/if}
    </div>
  {:else if rows.length === 0}
    <EmptyState title={empty} />
  {:else}
    <DataTable caption={title} {columns} {rows} {rowKey} {rowHref} />
  {/if}
  {#if loadState === "ready" && page !== undefined && page.total > page.size}
    <Pagination index={page.index} size={page.size} total={page.total} href={page.href} />
  {/if}
</div>
