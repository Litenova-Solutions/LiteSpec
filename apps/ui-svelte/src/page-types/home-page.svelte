<script lang="ts">
  // The home page type of the LiteSpec shared UI package: the header, the
  // first-run onboarding with its entry points, the metric row, each waiting
  // work queue with its table or empty state, each built with `workList`, and the period summary chart.
  // The route passes one home region per prop; it never passes layout. The
  // route passes onboarding only when the workspace holds no operational
  // records, and two or four metrics, so no row holds a single trailing
  // tile. A column with a cell snippet renders its own cell.
  import type { Snippet } from "svelte";
  import type { Href, Label, LoadState, MoneyValue } from "../types";
  import type { CheckedWorkList } from "./row-tables";
  import ChartCard from "../charts/chart-card.svelte";
  import DataTable from "../data/data-table.svelte";
  import EmptyState from "../data/empty-state.svelte";
  import ActionList from "../layout/action-list.svelte";
  import MetricGrid from "../layout/metric-grid.svelte";
  import Section from "../layout/section.svelte";
  import Button from "../fields/button.svelte";
  import { uiLabels } from "../labels";

  type Metric = {
    key: string;
    label: Label;
    value: Label | MoneyValue;
  };

  type SummaryChart = {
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

  type Onboarding = {
    heading: Label;
    message: Label;
    stepsLabel: Label;
    steps: { key: string; label: Label; href: Href }[];
  };

  type Props = {
    title: Label;
    description?: Label | undefined;
    metrics?: Metric[] | undefined;
    workLists: CheckedWorkList[];
    summaryChart?: SummaryChart | undefined;
    onboarding?: Onboarding | undefined;
    notice?: Snippet | undefined;
  };

  let { title, description, metrics, workLists, summaryChart, onboarding, notice }: Props = $props();

  const labels = uiLabels();
</script>

<div data-page-type="HomePage" class="ui-page-regions grid w-full">
  <header class="grid gap-4">
    <h1 class="text-2xl font-medium">{title}</h1>
    {#if description !== undefined && description !== ""}
      <p class="text-sm text-muted-foreground">{description}</p>
    {/if}
  </header>
  {#if onboarding !== undefined}
    <Section heading={onboarding.heading}>
      <p class="text-sm text-muted-foreground">{onboarding.message}</p>
      <ActionList label={onboarding.stepsLabel} items={onboarding.steps} />
    </Section>
  {/if}
  {#if notice}
    {@render notice()}
  {/if}
  {#if metrics !== undefined && metrics.length > 0}
    <MetricGrid items={metrics} />
  {/if}
  {#each workLists as workList (workList.key)}
    <Section heading={workList.title} description={workList.description}>
      {#if workList.state === "loading"}
        <p role="status" class="py-6 text-sm text-muted-foreground">{labels.loading}</p>
      {:else if workList.state === "error"}
        <div class="grid justify-items-center gap-4 px-4 py-6 text-center">
          <p role="alert" class="text-sm text-muted-foreground">{workList.errorText}</p>
          {#if workList.onRetry}
            <Button label={labels.retry} onSelect={workList.onRetry} tone="secondary" />
          {/if}
        </div>
      {:else if workList.rows.length === 0}
        <EmptyState title={workList.empty} />
      {:else}
        <DataTable
          caption={workList.title}
          columns={workList.columns}
          rows={workList.rows}
          rowKey={workList.rowKey}
          rowHref={workList.rowHref}
        />
      {/if}
    </Section>
  {/each}
  {#if summaryChart !== undefined}
    <ChartCard
      title={summaryChart.title}
      description={summaryChart.description}
      categories={summaryChart.categories}
      series={summaryChart.series}
      formatValue={summaryChart.formatValue}
      state={summaryChart.state}
      empty={summaryChart.empty}
      errorText={summaryChart.errorText}
      onRetry={summaryChart.onRetry}
    />
  {/if}
</div>
