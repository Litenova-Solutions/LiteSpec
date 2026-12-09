<script lang="ts">
  import { BarChart, LineChart } from 'layerchart';
  import ChartColumn from '@lucide/svelte/icons/chart-column';
  import Inbox from '@lucide/svelte/icons/inbox';
  import Table2 from '@lucide/svelte/icons/table-2';
  import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
  import type { Snippet } from 'svelte';
  import * as Button from '#lib/components/ui/button/index.js';
  import * as Card from '#lib/components/ui/card/index.js';
  import * as Chart from '#lib/components/ui/chart/index.js';
  import * as Empty from '#lib/components/ui/empty/index.js';
  import { Skeleton } from '#lib/components/ui/skeleton/index.js';
  import * as Table from '#lib/components/ui/table/index.js';
  import { formatCellText, type ChartSeries } from './table-helpers.js';
  import { cn } from '#lib/utils.js';
  import type { ChartConfig } from '#lib/components/ui/chart/index.js';

  let {
    title,
    description = undefined,
    series,
    data,
    xKey,
    xLabel = undefined,
    formatValue = undefined,
    locale = undefined,
    chartType = $bindable<'bar' | 'line'>('bar'),
    allowChartTypeToggle = false,
    barLabel = 'Bar',
    lineLabel = 'Line',
    chartTypeGroupLabel = 'Chart type',
    controls = undefined,
    surface = 'card',
    loading = false,
    loadingLabel = 'Loading chart data',
    error = null,
    errorTitle = 'Unable to load chart',
    retryLabel = 'Retry',
    onRetry = undefined,
    emptyText = 'No data yet',
    chartViewLabel = 'Chart view',
    tableViewLabel = 'Table view',
    class: className = '',
  }: {
    title: string;
    description?: string | undefined;
    series: readonly ChartSeries[];
    data: readonly Record<string, string | number>[];
    xKey: string;
    xLabel?: string | undefined;
    formatValue?: ((value: number) => string) | undefined;
    locale?: string | undefined;
    chartType?: 'bar' | 'line' | undefined;
    allowChartTypeToggle?: boolean | undefined;
    barLabel?: string | undefined;
    lineLabel?: string | undefined;
    chartTypeGroupLabel?: string | undefined;
    controls?: Snippet | undefined;
    surface?: 'card' | 'plain' | undefined;
    loading?: boolean | undefined;
    loadingLabel?: string | undefined;
    error?: string | null | undefined;
    errorTitle?: string | undefined;
    retryLabel?: string | undefined;
    onRetry?: (() => void) | undefined;
    emptyText?: string | undefined;
    chartViewLabel?: string | undefined;
    tableViewLabel?: string | undefined;
    class?: string | undefined;
  } = $props();

  const paletteSize = 5;

  function seriesColor(index: number, colorVar?: string): string {
    if (colorVar !== undefined) return colorVar;
    return `var(--chart-${(index % paletteSize) + 1})`;
  }

  function toChartNumber(value: string | number | undefined): number | null {
    if (typeof value === 'number') return Number.isFinite(value) ? value : null;
    if (typeof value === 'string') {
      const parsed = Number(value);
      return Number.isFinite(parsed) ? parsed : null;
    }
    return null;
  }

  const formatNumber = $derived(
    formatValue ?? ((value: number) => value.toLocaleString(locale)),
  );

  function formatTableValue(row: Record<string, string | number>, key: string): string {
    const parsed = toChartNumber(row[key]);
    return parsed === null ? '-' : formatNumber(parsed);
  }

  let view = $state<'chart' | 'table'>('chart');

  function toggleView(): void {
    view = view === 'chart' ? 'table' : 'chart';
  }

  const chartConfig = $derived<ChartConfig>(
    Object.fromEntries(
      series.map((entry, index) => [
        entry.key,
        { label: entry.label, color: seriesColor(index, entry.colorVar) },
      ]),
    ),
  );

  const layerSeries = $derived(
    series.map((entry) => ({
      key: entry.key,
      label: entry.label,
      value: (row: Record<string, string | number>) => toChartNumber(row[entry.key]),
      color: seriesColor(series.findIndex((item) => item.key === entry.key), entry.colorVar),
    })),
  );

  const yKey = $derived(series.length > 0 && series[0] !== undefined ? series[0].key : xKey);
  const xHeader = $derived(xLabel ?? xKey);
  const isEmpty = $derived(data.length === 0);
  const hasError = $derived(error != null && error !== '');
  const canToggle = $derived(!loading && !isEmpty && !hasError);
  const showHeaderCluster = $derived(controls !== undefined || canToggle);
</script>

{#snippet headerRow()}
  <div class="flex flex-wrap items-start justify-between gap-x-4 gap-y-2">
    <div class="flex min-w-44 flex-1 flex-col gap-1">
      <Card.Title>{title}</Card.Title>
      {#if description !== undefined}
        <Card.Description>{description}</Card.Description>
      {/if}
    </div>
    {#if showHeaderCluster}
      <div class="flex flex-wrap items-center gap-1.5">
        {#if controls !== undefined}
          {@render controls()}
        {/if}
        {#if allowChartTypeToggle && canToggle}
          <div role="group" aria-label={chartTypeGroupLabel} class="flex items-center gap-1.5">
            <Button.Root
              variant={chartType === 'bar' ? 'secondary' : 'ghost'}
              size="sm"
              class="min-h-8"
              aria-pressed={chartType === 'bar'}
              onclick={() => (chartType = 'bar')}
            >
              {barLabel}
            </Button.Root>
            <Button.Root
              variant={chartType === 'line' ? 'secondary' : 'ghost'}
              size="sm"
              class="min-h-8"
              aria-pressed={chartType === 'line'}
              onclick={() => (chartType = 'line')}
            >
              {lineLabel}
            </Button.Root>
          </div>
        {/if}
        {#if canToggle}
          <Button.Root
            variant="ghost"
            size="sm"
            class="min-h-8 shrink-0"
            onclick={toggleView}
            aria-pressed={view === 'table'}
            aria-label={view === 'chart' ? tableViewLabel : chartViewLabel}
          >
            {#if view === 'chart'}
              <Table2 class="size-4" aria-hidden="true" />
              <span class="hidden @md:inline">{tableViewLabel}</span>
            {:else}
              <ChartColumn class="size-4" aria-hidden="true" />
              <span class="hidden @md:inline">{chartViewLabel}</span>
            {/if}
          </Button.Root>
        {/if}
      </div>
    {/if}
  </div>
{/snippet}

{#snippet bodyContent()}
  {#if loading}
    <div role="status">
      <span class="sr-only">{loadingLabel}</span>
      <Skeleton class="h-64 w-full" aria-hidden="true" />
    </div>
  {:else if hasError}
    <Empty.Root>
      <Empty.Header>
        <Empty.Media variant="icon">
          <TriangleAlertIcon class="size-4" aria-hidden="true" />
        </Empty.Media>
        <Empty.Title>{errorTitle}</Empty.Title>
        <Empty.Description>{error}</Empty.Description>
      </Empty.Header>
      {#if onRetry !== undefined}
        <Empty.Content>
          <Button.Root variant="outline" size="sm" class="min-h-8" onclick={onRetry}>
            {retryLabel}
          </Button.Root>
        </Empty.Content>
      {/if}
    </Empty.Root>
  {:else if isEmpty}
    <Empty.Root>
      <Empty.Header>
        <Empty.Media variant="icon">
          <Inbox class="size-4" aria-hidden="true" />
        </Empty.Media>
        <Empty.Title>{emptyText}</Empty.Title>
      </Empty.Header>
    </Empty.Root>
  {:else if view === 'table'}
    <!-- svelte-ignore a11y_no_noninteractive_tabindex -->
    <div
      role="region"
      tabindex="0"
      aria-label={title}
      class="overflow-x-auto overflow-y-hidden"
    >
      <Table.Root>
        <Table.Header>
          <Table.Row>
            <Table.Head>{xHeader}</Table.Head>
            {#each series as entry (entry.key)}
              <Table.Head class="text-right">{entry.label}</Table.Head>
            {/each}
          </Table.Row>
        </Table.Header>
        <Table.Body>
          {#each data as row, rowIndex (rowIndex)}
            <Table.Row>
              <Table.Cell>{formatCellText(row[xKey])}</Table.Cell>
              {#each series as entry (entry.key)}
                <Table.Cell class="text-right tabular-nums">
                  {formatTableValue(row, entry.key)}
                </Table.Cell>
              {/each}
            </Table.Row>
          {/each}
        </Table.Body>
      </Table.Root>
    </div>
  {:else}
    {#if series.length > 1}
      <div class="mb-3 flex flex-wrap items-center gap-4 text-xs text-muted-foreground">
        {#each series as entry (entry.key)}
          <span class="inline-flex items-center gap-1.5">
            <span
              class="size-2.5 rounded-full"
              style="background-color: {chartConfig[entry.key]?.color ?? seriesColor(series.findIndex((item) => item.key === entry.key), entry.colorVar)}"
              aria-hidden="true"
            ></span>
            {entry.label}
          </span>
        {/each}
      </div>
    {/if}
    <Chart.Container
      config={chartConfig}
      class="h-64 w-full [&_.lc-axis-tick:nth-of-type(even)]:hidden @md:[&_.lc-axis-tick:nth-of-type(even)]:block"
    >
      {#if chartType === 'line'}
        <LineChart
          data={[...data]}
          x={xKey}
          y={yKey}
          series={layerSeries}
          padding={{ left: 48, right: 12, top: 8, bottom: 24 }}
        >
          {#snippet tooltip()}
            <Chart.Tooltip />
          {/snippet}
        </LineChart>
      {:else}
        <BarChart
          data={[...data]}
          x={xKey}
          y={yKey}
          series={layerSeries}
          seriesLayout={layerSeries.length > 1 ? 'group' : 'overlap'}
          padding={{ left: 48, right: 12, top: 8, bottom: 24 }}
          props={{
            bars: {
              stroke: 'none',
              strokeWidth: 0,
              radius: 4,
              rounded: 'top',
            },
            highlight: { area: { fill: 'none' } },
          }}
        >
          {#snippet tooltip()}
            <Chart.Tooltip />
          {/snippet}
        </BarChart>
      {/if}
    </Chart.Container>
  {/if}
{/snippet}

{#if surface === 'plain'}
  <section class={cn('@container space-y-3', className)}>
    {@render headerRow()}
    <div aria-busy={loading}>
      {@render bodyContent()}
    </div>
  </section>
{:else}
  <Card.Root class={cn('@container', className)}>
    <Card.Header>
      {@render headerRow()}
    </Card.Header>
    <Card.Content aria-busy={loading}>
      {@render bodyContent()}
    </Card.Content>
  </Card.Root>
{/if}
