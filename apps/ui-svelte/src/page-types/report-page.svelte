<script lang="ts" generics="Row extends RowData">
  // The report page type of the LiteSpec shared UI package: the header with
  // the period selector and the export action, the metric row, the period
  // chart, and the body table with its empty state. The route passes one
  // report region per prop; it never passes layout. The body table lists the
  // query rows in the order the route passes them; a column with a cell
  // snippet renders its own cell. Without a drill the route passes no link
  // column, so the fallback address never renders.
  import type { RowData } from "@tanstack/table-core";
  import type { Column, Command, Filter, Href, Label, LoadState, MoneyValue } from "../types";
  import ChartCard from "../charts/chart-card.svelte";
  import DataTable from "../data/data-table.svelte";
  import EmptyState from "../data/empty-state.svelte";
  import FilterBar from "../data/filter-bar.svelte";
  import MetricGrid from "../layout/metric-grid.svelte";
  import Section from "../layout/section.svelte";
  import Button from "../fields/button.svelte";
  import { uiLabels } from "../labels";

  type Metric = {
    key: string;
    label: Label;
    value: Label | MoneyValue;
  };

  type ReportChart = {
    title: Label;
    description?: Label | undefined;
    categories: Label[];
    series: { key: string; label: Label; values: number[] }[];
    formatValue: (value: number) => Label;
    state: LoadState;
    empty: Label;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  type Props<Row> = {
    title: Label;
    description?: Label | undefined;
    period?: Filter[] | undefined;
    filterValues: Record<string, string | null>;
    onFilter: (key: string, value: string | null) => void;
    metrics?: Metric[] | undefined;
    bodyTitle: Label;
    columns: Column<Row>[];
    rows: Row[];
    rowKey: (row: Row) => string;
    rowHref?: ((row: Row) => Href) | undefined;
    chart?: ReportChart | undefined;
    export?: Command | undefined;
    state: LoadState;
    empty: Label;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  let {
    title,
    description,
    period,
    filterValues,
    onFilter,
    metrics,
    bodyTitle,
    columns,
    rows,
    rowKey,
    rowHref,
    chart,
    export: exportCommand,
    state: loadState,
    empty,
    errorText,
    onRetry,
  }: Props<Row> = $props();

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  const labels = uiLabels();

</script>

<div data-page-type="ReportPage" class="ui-page-regions mx-auto grid w-full max-w-7xl gap-4">
  <header class="grid gap-4">
    <div class="flex flex-wrap items-center justify-between gap-2">
      <h1 class="text-2xl font-medium">{title}</h1>
      {#if exportCommand}
        <Button
          label={exportCommand.label}
          href={exportCommand.href}
          onSelect={exportCommand.onSelect}
          tone={exportCommand.tone ?? "primary"}
          disabled={exportCommand.disabled ?? false}
        />
      {/if}
    </div>
    {#if description !== undefined && description !== ""}
      <p class="text-sm text-muted-foreground">{description}</p>
    {/if}
    {#if period !== undefined && period.length > 0}
      <FilterBar filters={period} values={filterValues} {onFilter} />
    {/if}
  </header>
  {#if loadState === "loading"}
    <p role="status" class="py-6 text-sm text-muted-foreground">{labels.loading}</p>
  {:else if loadState === "error"}
    <div class="grid justify-items-center gap-4 px-4 py-6 text-center">
      <p role="alert" class="text-sm text-muted-foreground">{errorText}</p>
      {#if onRetry}
        <Button label={labels.retry} onSelect={onRetry} tone="secondary" />
      {/if}
    </div>
  {:else if rows.length === 0 && (metrics === undefined || metrics.length === 0) && chart === undefined}
    <EmptyState title={empty} />
  {:else}
    {#if metrics !== undefined && metrics.length > 0}
      <MetricGrid items={metrics} />
    {/if}
    {#if chart !== undefined}
      <ChartCard
        title={chart.title}
        description={chart.description}
        categories={chart.categories}
        series={chart.series}
        formatValue={chart.formatValue}
        state={chart.state}
        empty={chart.empty}
        errorText={chart.errorText}
        onRetry={chart.onRetry}
      />
    {/if}
    <Section heading={bodyTitle}>
      {#if rows.length === 0}
        <EmptyState title={empty} />
      {:else}
        <DataTable caption={bodyTitle} {columns} {rows} {rowKey} {rowHref} />
      {/if}
    </Section>
  {/if}
</div>
