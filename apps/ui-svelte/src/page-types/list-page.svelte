<script lang="ts" generics="Row extends RowData">
  // The list page type of the LiteSpec shared UI package: the header, the
  // named filter presets, the filter row, the table or empty state, and the
  // page window. The route passes one list region per prop; it never passes
  // layout. A column with as "cell:<Name>" renders its own cell snippet.
  import type { RowData } from "@tanstack/table-core";
  import type { Column, Command, Filter, Href, Label, LoadState } from "../types";
  import DataTable from "../data/data-table.svelte";
  import EmptyState from "../data/empty-state.svelte";
  import FilterBar from "../data/filter-bar.svelte";
  import Pagination from "../data/pagination.svelte";
  import Button from "../fields/button.svelte";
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
    views?: View[] | undefined;
    filters?: Filter[] | undefined;
    filterValues: Record<string, string | null>;
    onFilter: (key: string, value: string | null) => void;
    columns: Column<Row>[];
    rows: Row[];
    rowKey: (row: Row) => string;
    rowHref: (row: Row) => Href;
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
    views,
    filters,
    filterValues,
    onFilter,
    columns,
    rows,
    rowKey,
    rowHref,
    state,
    empty,
    errorText,
    onRetry,
    page,
  }: Props<Row> = $props();

  const labels = uiLabels();
</script>

<div data-page-type="ListPage" class="ui-page-regions mx-auto grid w-full max-w-7xl">
  <header class="grid gap-4">
    <div class="flex flex-wrap items-center justify-between gap-2">
      <h1 class="text-2xl font-medium">{title}</h1>
      {#if primary}
        <Button
          label={primary.label}
          href={primary.href}
          onSelect={primary.onSelect}
          tone={primary.tone ?? "primary"}
          disabled={primary.disabled ?? false}
        />
      {/if}
    </div>
    {#if description !== undefined && description !== ""}
      <p class="text-sm text-muted-foreground">{description}</p>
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
  {#if filters !== undefined && filters.length > 0}
    <FilterBar {filters} values={filterValues} {onFilter} />
  {/if}
  {#if state === "loading"}
    <p role="status" class="py-6 text-sm text-muted-foreground">{labels.loading}</p>
  {:else if state === "error"}
    <div class="grid justify-items-center gap-4 px-4 py-6 text-center">
      <p role="alert" class="text-sm text-muted-foreground">{errorText}</p>
      {#if onRetry}
        <Button label={labels.retry} onSelect={onRetry} tone="secondary" />
      {/if}
    </div>
  {:else if rows.length === 0}
    <EmptyState title={empty} action={primary} />
  {:else}
    <DataTable caption={title} {columns} {rows} {rowKey} {rowHref} />
  {/if}
  {#if state === "ready" && page !== undefined && page.total > page.size}
    <Pagination index={page.index} size={page.size} total={page.total} href={page.href} />
  {/if}
</div>
