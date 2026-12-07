<script lang="ts">
  // The chart card of the LiteSpec shared UI package: one titled card with
  // four chart kinds behind one table view toggle. Grouped bars keep the
  // theme chart tokens per series. The period grid draws eight stacked
  // segments per category from the first series. The line chart draws one
  // polyline per series with gridlines and an optional reference line. The
  // ranked bars list categories with a proportional track. The route passes
  // the positions, the series and the value words; the toggle words come
  // from the package labels.
  import { ChevronRight } from "@lucide/svelte";
  import Button from "../fields/button.svelte";
  import EmptyState from "../data/empty-state.svelte";
  import { uiLabels } from "../labels";
  import type { AreaRef, CardSource, Label, LoadState } from "../types";

  type Series = {
    key: string;
    label: Label;
    values: number[];
  };

  type ChartKind = "grouped-bar" | "period-grid" | "line" | "ranked-bars";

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
    kind?: ChartKind | undefined;
    area?: AreaRef | undefined;
    source?: CardSource | undefined;
    referenceLine?: { value: number; label: Label } | undefined;
    endLabels?: boolean | undefined;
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
    kind = "grouped-bar",
    area = undefined,
    source = undefined,
    referenceLine = undefined,
    endLabels = undefined,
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

  // The first series drives the single value views. The period grid and the
  // ranked bars show one value per category, so they read the head series
  // while the ceiling still spans every series.
  const firstSeries = $derived(series.length > 0 ? series[0] : undefined);

  // The period grid fill: eight stacked segments per category column,
  // filled bottom up in proportion to value over ceiling.
  const gridRows = 8;
  const gridRowOrder = [7, 6, 5, 4, 3, 2, 1, 0];
  const gridValues = $derived(
    categories.map((_, index) => (firstSeries === undefined ? 0 : valueFor(firstSeries, index))),
  );

  function filledFor(value: number): number {
    if (!(ceiling > 0)) return 0;
    return Math.round((value / ceiling) * gridRows);
  }

  // The ranked bars list: one row per category from the head series, ordered
  // from the largest value down, with a track filled by value over ceiling.
  const rankedRows = $derived(
    firstSeries === undefined
      ? []
      : categories
          .map((label, index) => ({
            key: String(index),
            label,
            value: valueFor(firstSeries, index),
          }))
          .sort((a, b) => b.value - a.value),
  );

  function rankedPct(value: number): number {
    if (!(ceiling > 0)) return 0;
    return Math.min(100, Math.max(0, (value / ceiling) * 100));
  }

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
  const fractions = [0, 0.25, 0.5, 0.75, 1];
  const gutter = $derived.by(() => {
    const widest = fractions.reduce(
      (max, fraction) => Math.max(max, formatValue(ceiling * fraction).length),
      0,
    );
    return Math.max(64, Math.ceil(widest * 7.5) + 16);
  });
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

  // The line geometry shares the bar slots, so the points sit over the same
  // category centres. Series zero draws in the first chart token and later
  // series share the second token, per the card contract.
  const lastIndex = $derived(categories.length - 1);
  const lineWidth = $derived(chartWidth + (endLabels === true ? 64 : 0));

  function lineX(categoryIndex: number): number {
    return gutter + edgePad + categoryIndex * slotWidth + slotWidth / 2;
  }

  function lineY(value: number): number {
    if (!(ceiling > 0)) return topPad + plotHeight;
    return topPad + plotHeight - (value / ceiling) * plotHeight;
  }

  function pointsFor(entry: Series): string {
    return categories
      .map((_, index) => `${lineX(index)},${lineY(valueFor(entry, index))}`)
      .join(" ");
  }

  function areaFor(entry: Series): string {
    if (categories.length === 0) return "";
    const baseY = topPad + plotHeight;
    const firstX = lineX(0);
    const firstY = lineY(valueFor(entry, 0));
    const rest = categories
      .slice(1)
      .map((_, offset) => `L ${lineX(offset + 1)} ${lineY(valueFor(entry, offset + 1))}`)
      .join(" ");
    const lastX = lineX(categories.length - 1);
    return `M ${firstX} ${firstY} ${rest} L ${lastX} ${baseY} L ${firstX} ${baseY} Z`;
  }

  function refY(value: number): number {
    const y = lineY(value);
    return Math.min(Math.max(y, topPad), topPad + plotHeight);
  }
</script>

<section
  data-surface="card"
  data-area={area?.key}
  data-area-slot={area ? String(area.slot) : undefined}
  aria-label={title}
  class="ui-card flex flex-col overflow-hidden rounded-lg border border-border bg-card text-card-foreground"
>
  <header class="ui-card-head flex items-center gap-3 px-6">
    {#if area?.label !== undefined && area.label !== ""}
      <span class="ui-area-chip inline-flex h-8 shrink-0 items-center px-3 text-xs font-medium">
        {area.label}
      </span>
    {/if}
    <div class="grid min-w-0 flex-1 gap-1">
      <h2 class="text-lg font-medium leading-tight">{title}</h2>
      {#if description !== undefined && description !== ""}
        <p class="text-sm text-muted-foreground">{description}</p>
      {/if}
    </div>
    {#if loadState === "ready" && hasData}
      <button
        type="button"
        aria-pressed={tableOpen}
        onclick={() => (tableOpen = !tableOpen)}
        class="inline-flex h-8 items-center justify-center gap-2 rounded-md bg-secondary px-4 py-2 text-sm font-medium whitespace-nowrap text-secondary-foreground transition-colors outline-none hover:bg-secondary/80 focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2"
      >
        {tableOpen ? labels.chartView : labels.tableView}
      </button>
    {/if}
  </header>
  <div class="grid gap-4 p-6">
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
    {:else if kind === "period-grid"}
      <div
        role="img"
        aria-label={description ?? title}
        class="flex items-end gap-2"
      >
        {#each categories as category, categoryIndex (categoryIndex)}
          {@const filled = filledFor(gridValues[categoryIndex] ?? 0)}
          {@const isLast = categoryIndex === categories.length - 1}
          <div class="grid flex-1 gap-1">
            {#each gridRowOrder as level (level)}
              {@const active = level < filled}
              <span
                aria-hidden="true"
                class="h-4 w-full rounded-sm {active
                  ? isLast
                    ? 'bg-chart-1 fill-chart-1'
                    : 'bg-chart-2 fill-chart-2'
                  : 'bg-muted fill-muted'}"
              ></span>
            {/each}
            <p class="mt-1 text-center text-xs text-muted-foreground">{category}</p>
          </div>
        {/each}
      </div>
    {:else if kind === "line"}
      <ul class="flex flex-wrap items-center gap-2 text-sm">
        {#each series as entry, seriesIndex (entry.key)}
          <li class="flex items-center gap-2">
            <span
              aria-hidden="true"
              class="inline-block h-3 w-3 rounded-sm {seriesIndex === 0 ? 'bg-chart-1' : 'bg-chart-2'}"
            ></span>
            {entry.label}
          </li>
        {/each}
      </ul>
      <div bind:clientWidth={frameWidth} class="w-full overflow-x-auto">
        <svg
          role="img"
          aria-label={description ?? title}
          width={lineWidth}
          height={chartHeight}
          viewBox="0 0 {lineWidth} {chartHeight}"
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
          {#if referenceLine !== undefined}
            {@const markY = refY(referenceLine.value)}
            <line
              x1={gutter}
              y1={markY}
              x2={chartWidth - edgePad}
              y2={markY}
              class="stroke-muted-foreground"
              stroke-dasharray="4 4"
              stroke-width="1.5"
            />
            <text
              x={chartWidth - edgePad}
              y={markY - 6}
              text-anchor="end"
              class="fill-muted-foreground text-xs"
            >
              {referenceLine.label}
            </text>
          {/if}
          {#if firstSeries !== undefined}
            <path d={areaFor(firstSeries)} class="fill-chart-1 opacity-20" />
          {/if}
          {#each series as entry, seriesIndex (entry.key)}
            <polyline
              points={pointsFor(entry)}
              fill="none"
              stroke-width="2.25"
              stroke-linecap="round"
              stroke-linejoin="round"
              class={seriesIndex === 0 ? "stroke-chart-1" : "stroke-chart-2"}
            />
          {/each}
          {#each series as entry, seriesIndex (entry.key)}
            {@const dotX = lineX(lastIndex)}
            {@const dotY = lineY(valueFor(entry, lastIndex))}
            <circle
              cx={dotX}
              cy={dotY}
              r="3"
              class={seriesIndex === 0 ? "fill-chart-1" : "fill-chart-2"}
            >
              <title>{entry.label}: {formatValue(valueFor(entry, lastIndex))}</title>
            </circle>
          {/each}
          {#if endLabels === true}
            {#each series as entry (entry.key)}
              {@const endX = lineX(lastIndex)}
              {@const endY = lineY(valueFor(entry, lastIndex))}
              <text
                x={endX + 8}
                y={endY + 4}
                class="fill-muted-foreground text-xs tabular-nums"
              >
                {formatValue(valueFor(entry, lastIndex))}
              </text>
            {/each}
          {/if}
          {#each categories as category, categoryIndex (categoryIndex)}
            <text
              x={lineX(categoryIndex)}
              y={topPad + plotHeight + 20}
              text-anchor="middle"
              class="fill-muted-foreground text-xs"
            >
              {category}
            </text>
          {/each}
        </svg>
      </div>
    {:else if kind === "ranked-bars"}
      <ul class="grid gap-3">
        {#each rankedRows as row (row.key)}
          {@const pct = rankedPct(row.value)}
          <li class="grid gap-1">
            <div class="flex items-center justify-between gap-2 text-sm">
              <span class="font-medium">{row.label}</span>
              <span class="tabular-nums text-muted-foreground">{formatValue(row.value)}</span>
            </div>
            <div class="h-1.5 w-full overflow-hidden rounded-full bg-muted">
              <div class="h-1.5 rounded-full bg-chart-1" style="width: {pct}%"></div>
            </div>
          </li>
        {/each}
      </ul>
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
  {#if source !== undefined}
    <footer class="ui-card-foot flex items-center justify-between gap-2 px-6">
      <p class="text-xs text-muted-foreground">{source.label}</p>
      {#if source.href !== undefined && source.href !== ""}
        <a
          href={source.href}
          class="inline-flex items-center gap-1 rounded-sm text-xs font-medium text-muted-foreground outline-none hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring"
        >
          {source.linkLabel ?? source.label}
          <ChevronRight size={16} class="size-4 shrink-0" aria-hidden="true" />
        </a>
      {/if}
    </footer>
  {/if}
</section>
