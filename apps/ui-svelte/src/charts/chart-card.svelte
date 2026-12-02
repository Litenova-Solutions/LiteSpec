<script lang="ts">
  // The chart card of the LiteSpec shared UI package: one grouped bar chart
  // with a table view behind a toggle, drawing each series in its own color
  // from the theme chart tokens. The route passes the positions, the series
  // and the value words; the toggle words come from the package labels.
  import Button from "../fields/button.svelte";
  import EmptyState from "../data/empty-state.svelte";
  import { uiLabels } from "../labels";
  import type { Label, LoadState } from "../types";

  type Series = {
    key: string;
    label: Label;
    values: number[];
  };

  type Props = {
    title: Label;
    description?: Label | undefined;
    categories: Label[];
    series: Series[];
    formatValue: (value: number) => Label;
    state: LoadState;
    empty: Label;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  let {
    title,
    description,
    categories,
    series,
    formatValue,
    state: loadState,
    empty,
    errorText,
    onRetry,
  }: Props = $props();

  const labels = uiLabels();

  // One fill per series from the five theme chart tokens, shared by the bars
  // and the legend swatches, so the legend stays true across the chart.
  // Positions never take a color of their own. A chart holds at most five
  // series, one per token; a sixth series has no color of its own, so the
  // chart refuses it rather than repeat a color the legend already names.
  const seriesFill = [
    "fill-chart-1",
    "fill-chart-2",
    "fill-chart-3",
    "fill-chart-4",
    "fill-chart-5",
  ] as const;

  const seriesSwatch = [
    "bg-chart-1",
    "bg-chart-2",
    "bg-chart-3",
    "bg-chart-4",
    "bg-chart-5",
  ] as const;

  $effect.pre(() => {
    if (series.length > seriesFill.length) {
      throw new Error(`A chart holds at most ${seriesFill.length} series; this one has ${series.length}.`);
    }
  });

  function fillFor(index: number): string {
    return seriesFill[index] ?? "fill-chart-1";
  }

  function swatchFor(index: number): string {
    return seriesSwatch[index] ?? "bg-chart-1";
  }

  function valueFor(entry: Series, index: number): number {
    return entry.values[index] ?? 0;
  }

  const hasData = $derived(series.length > 0 && categories.length > 0);

  const positions = $derived(categories.map((label, index) => ({ label, index })));

  const ceiling = $derived(
    series.reduce(
      (top, entry) =>
        entry.values.reduce((inner, value) => Math.max(inner, value), top),
      0,
    ),
  );

  let tableOpen = $state(false);

  // The measured width of the plot frame. The geometry spreads the positions
  // across it in CSS pixels, so the axis words keep the text size and never
  // scale with the frame; a frame narrower than the natural width scrolls.
  let frameWidth = $state(0);

  // The bar geometry in CSS pixels: one group per position centred in its
  // slot, one bar per series inside it, heights against the largest value.
  // A zero ceiling draws flat.
  const plotHeight = 200;
  const topPad = 12;
  const bottomPad = 44;
  const gutter = 64;
  const edgePad = 8;
  const barWidth = 14;
  const seriesGap = 6;
  const groupGap = 28;

  const groupWidth = $derived(
    series.length * barWidth + Math.max(0, series.length - 1) * seriesGap,
  );

  const naturalWidth = $derived(
    gutter + 2 * edgePad + categories.length * (groupWidth + groupGap),
  );

  const chartWidth = $derived(Math.max(naturalWidth, frameWidth));

  const slotWidth = $derived(
    categories.length > 0 ? (chartWidth - gutter - 2 * edgePad) / categories.length : 0,
  );

  const chartHeight = topPad + plotHeight + bottomPad;

  const fractions = [0, 0.25, 0.5, 0.75, 1];

  function barHeight(value: number): number {
    if (!(ceiling > 0) || !(value > 0)) return 0;
    return (value / ceiling) * plotHeight;
  }

  function barY(value: number): number {
    return topPad + plotHeight - barHeight(value);
  }

  function groupX(categoryIndex: number): number {
    return gutter + edgePad + categoryIndex * slotWidth + (slotWidth - groupWidth) / 2;
  }

  function barX(categoryIndex: number, seriesIndex: number): number {
    return groupX(categoryIndex) + seriesIndex * (barWidth + seriesGap);
  }

  function groupLabelX(categoryIndex: number): number {
    return groupX(categoryIndex) + groupWidth / 2;
  }
</script>

<div class="grid gap-4 rounded-md border border-border bg-card p-6 text-card-foreground">
  <div class="flex flex-wrap items-center justify-between gap-2">
    <h2 class="text-lg font-medium">{title}</h2>
    {#if loadState === "ready" && hasData}
      <button
        type="button"
        aria-pressed={tableOpen}
        onclick={() => (tableOpen = !tableOpen)}
        class="inline-flex h-9 items-center justify-center gap-2 rounded-md bg-secondary px-4 py-2 text-sm font-medium whitespace-nowrap text-secondary-foreground transition-colors outline-none hover:bg-secondary/80 focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2"
      >
        {tableOpen ? labels.chartView : labels.tableView}
      </button>
    {/if}
  </div>
  {#if description !== undefined && description !== ""}
    <p class="text-sm text-muted-foreground">{description}</p>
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
  {:else if !hasData}
    <EmptyState title={empty} />
  {:else if tableOpen}
    <div
      class="relative w-full overflow-x-auto outline-none focus-visible:ring-2 focus-visible:ring-ring"
      role="region"
      aria-label={title}
    >
      <table class="w-full caption-bottom text-sm">
        <caption class="sr-only">{title}</caption>
        <thead>
          <tr class="border-b">
            <th scope="col" aria-hidden="true" class="h-8 px-2 align-middle"></th>
            {#each positions as position (position.index)}
              <th scope="col" class="h-8 px-2 align-middle font-medium whitespace-nowrap text-muted-foreground text-right tabular-nums">
                {position.label}
              </th>
            {/each}
          </tr>
        </thead>
        <tbody>
          {#each series as entry, seriesIndex (entry.key)}
            <tr class="border-b transition-colors hover:bg-muted/50">
              <th scope="row" class="p-2 align-middle font-medium text-left">
                <span class="flex items-center gap-2">
                  <span aria-hidden="true" class="inline-block h-3 w-3 rounded-sm {swatchFor(seriesIndex)}"></span>
                  {entry.label}
                </span>
              </th>
              {#each positions as position (position.index)}
                <td class="p-2 align-middle text-right tabular-nums">
                  {formatValue(valueFor(entry, position.index))}
                </td>
              {/each}
            </tr>
          {/each}
        </tbody>
      </table>
    </div>
  {:else}
    <ul class="flex flex-wrap items-center gap-2 text-sm">
      {#each series as entry, seriesIndex (entry.key)}
        <li class="flex items-center gap-2">
          <span aria-hidden="true" class="inline-block h-3 w-3 rounded-sm {swatchFor(seriesIndex)}"></span>
          {entry.label}
        </li>
      {/each}
    </ul>
    <div bind:clientWidth={frameWidth} class="w-full overflow-x-auto">
    <svg
      role="img"
      aria-label={description ?? title}
      width={chartWidth}
      height={chartHeight}
      viewBox="0 0 {chartWidth} {chartHeight}"
      class="block"
    >
      {#each fractions as fraction (fraction)}
        {@const gridY = topPad + plotHeight * (1 - fraction)}
        <line x1={gutter} y1={gridY} x2={chartWidth - edgePad} y2={gridY} class="stroke-border" />
        <text
          x={gutter - 8}
          y={gridY + 4}
          text-anchor="end"
          class="fill-muted-foreground text-xs tabular-nums"
        >
          {formatValue(ceiling * fraction)}
        </text>
      {/each}
      {#each categories as category, categoryIndex (categoryIndex)}
        {#each series as entry, seriesIndex (entry.key)}
          {@const height = barHeight(valueFor(entry, categoryIndex))}
          <rect
            x={barX(categoryIndex, seriesIndex)}
            y={barY(valueFor(entry, categoryIndex))}
            width={barWidth}
            {height}
            class={fillFor(seriesIndex)}
          >
            <title>{entry.label}: {formatValue(valueFor(entry, categoryIndex))}</title>
          </rect>
        {/each}
        <text
          x={groupLabelX(categoryIndex)}
          y={topPad + plotHeight + 20}
          text-anchor="middle"
          class="fill-muted-foreground text-xs"
        >
          {category}
        </text>
      {/each}
    </svg>
    </div>
  {/if}
</div>
