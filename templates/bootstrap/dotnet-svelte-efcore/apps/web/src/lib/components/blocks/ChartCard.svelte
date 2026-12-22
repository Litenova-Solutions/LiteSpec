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
  import * as ToggleGroup from '#lib/components/ui/toggle-group/index.js';
  import { formatCellText, type ChartSeries } from './table-helpers.js';
  import { chartTextAlternative, hasErrorText, selectGroupValue } from './chart-helpers.js';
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
    loading = false,
    loadingLabel = 'Loading chart data',
    error = null,
    errorTitle = 'Unable to load chart',
    retryLabel = 'Retry',
    onRetry = undefined,
    emptyText = 'No data yet',
    viewGroupLabel = 'Chart or table',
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
    loading?: boolean | undefined;
    loadingLabel?: string | undefined;
    error?: string | null | undefined;
    errorTitle?: string | undefined;
    retryLabel?: string | undefined;
    onRetry?: (() => void) | undefined;
    emptyText?: string | undefined;
    viewGroupLabel?: string | undefined;
    chartViewLabel?: string | undefined;
    tableViewLabel?: string | undefined;
    class?: string | undefined;
  } = $props();

  const paletteSize = 5;
  const chartTypes = ['bar', 'line'] as const;
  const viewOptions = ['chart', 'table'] as const;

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
  const hasError = $derived(hasErrorText(error));
  const canToggle = $derived(!loading && !isEmpty && !hasError);
  const showHeaderActions = $derived(controls !== undefined || canToggle);
  // The text alternative names the chart and its series; every value is in the table view.
  const chartLabel = $derived(chartTextAlternative(title, series.map((entry) => entry.label)));
</script>

{#snippet headerActions()}
  <div class="flex flex-wrap items-center gap-1.5">
    {#if controls !== undefined}
      {@render controls()}
    {/if}
    {#if allowChartTypeToggle && canToggle}
      <ToggleGroup.Root
        type="single"
        variant="outline"
        size="sm"
        aria-label={chartTypeGroupLabel}
        value={chartType ?? 'bar'}
        onValueChange={(value) => {
          chartType = selectGroupValue(chartTypes, value, chartType ?? 'bar');
        }}
      >
        <ToggleGroup.Item value="bar" class="min-h-8">{barLabel}</ToggleGroup.Item>
        <ToggleGroup.Item value="line" class="min-h-8">{lineLabel}</ToggleGroup.Item>
      </ToggleGroup.Root>
    {/if}
    {#if canToggle}
      <ToggleGroup.Root
        type="single"
        variant="outline"
        size="sm"
        aria-label={viewGroupLabel}
        value={view}
        onValueChange={(value) => {
          view = selectGroupValue(viewOptions, value, view);
        }}
      >
        <ToggleGroup.Item value="chart" aria-label={chartViewLabel} class="min-h-8">
          <ChartColumn class="size-4" aria-hidden="true" />
          <span class="hidden @md:inline">{chartViewLabel}</span>
        </ToggleGroup.Item>
        <ToggleGroup.Item value="table" aria-label={tableViewLabel} class="min-h-8">
          <Table2 class="size-4" aria-hidden="true" />
          <span class="hidden @md:inline">{tableViewLabel}</span>
        </ToggleGroup.Item>
      </ToggleGroup.Root>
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
              <Table.Head class="text-end">{entry.label}</Table.Head>
            {/each}
          </Table.Row>
        </Table.Header>
        <Table.Body>
          {#each data as row, rowIndex (rowIndex)}
            <Table.Row>
              <Table.Cell>{formatCellText(row[xKey])}</Table.Cell>
              {#each series as entry (entry.key)}
                <Table.Cell class="text-end tabular-nums">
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
    <div role="img" aria-label={chartLabel}>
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
    </div>
  {/if}
{/snippet}

<Card.Root class={cn('@container', className)}>
  <Card.Header>
    <div class="flex min-w-0 flex-col gap-1">
      <Card.Title>{title}</Card.Title>
      {#if description !== undefined}
        <Card.Description>{description}</Card.Description>
      {/if}
    </div>
    {#if showHeaderActions}
      <Card.Action
        class="col-start-1 row-span-1 row-start-3 mt-2 justify-self-start @md/card-header:col-start-2 @md/card-header:row-span-2 @md/card-header:row-start-1 @md/card-header:mt-0 @md/card-header:justify-self-end"
      >
        {@render headerActions()}
      </Card.Action>
    {/if}
  </Card.Header>
  <Card.Content aria-busy={loading}>
    {@render bodyContent()}
  </Card.Content>
</Card.Root>
