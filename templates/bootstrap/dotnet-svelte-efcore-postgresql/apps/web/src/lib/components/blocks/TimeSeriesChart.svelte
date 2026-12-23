<script lang="ts" module>
	// Words the time series draws. The consumer supplies them localized.
	export interface TimeSeriesChartLabels {
		chartView: string;
		tableView: string;
		viewGroup: string;
		// Header of the date column of the table view.
		dateHeader: string;
		// Text of a value in a period with no data.
		noValue: string;
		loading: string;
		empty: string;
		errorTitle: string;
		retry: string;
	}
</script>

<script lang="ts">
	import { AreaChart, LineChart, Rule } from 'layerchart';
	import ChartColumn from '@lucide/svelte/icons/chart-column';
	import Inbox from '@lucide/svelte/icons/inbox';
	import Table2 from '@lucide/svelte/icons/table-2';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import * as Button from '#lib/components/ui/button/index.js';
	import * as Card from '#lib/components/ui/card/index.js';
	import * as Chart from '#lib/components/ui/chart/index.js';
	import * as Empty from '#lib/components/ui/empty/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import * as Table from '#lib/components/ui/table/index.js';
	import * as ToggleGroup from '#lib/components/ui/toggle-group/index.js';
	import { cn } from '#lib/utils.js';
	import { chartTextAlternative, hasErrorText, selectGroupValue } from './chart-helpers.js';
	import {
		checkSeriesCount,
		timeSeriesOf,
		type GapPolicy,
		type TimePoint,
		type TimeSeriesRow,
		type TickSpan,
	} from './chart-recipe-helpers.js';
	import type { ChartSeries } from './table-helpers.js';
	import type { ChartConfig } from '#lib/components/ui/chart/index.js';

	let {
		title,
		description = undefined,
		series,
		points,
		kind = 'line',
		gapPolicy = 'break',
		formatTick,
		formatValue = undefined,
		locale = undefined,
		referenceLine = undefined,
		labels,
		loading = false,
		error = null,
		onRetry = undefined,
		class: className = '',
	}: {
		title: string;
		description?: string | undefined;
		// One to three series, each with its label. Series colors follow the chart tokens in order.
		series: readonly ChartSeries[];
		// The periods in any order, each with an ISO day and one value per series, or null for a period with no data.
		points: readonly TimePoint[];
		kind?: 'line' | 'area' | undefined;
		// Break leaves a gap where a period has no data; connect runs the line across it.
		gapPolicy?: GapPolicy | undefined;
		// Label of a tick or of a date in the table. The span says the unit the axis is ticked by.
		formatTick: (date: string, span: TickSpan) => string;
		formatValue?: ((value: number) => string) | undefined;
		locale?: string | undefined;
		// A horizontal line across the chart, such as a budget or a target, with its text label.
		referenceLine?: { value: number; label: string } | undefined;
		labels: TimeSeriesChartLabels;
		loading?: boolean | undefined;
		// Error text in place of the chart. Null or empty means no error.
		error?: string | null | undefined;
		onRetry?: (() => void) | undefined;
		class?: string | undefined;
	} = $props();

	const paletteSize = 5;
	const viewOptions = ['chart', 'table'] as const;

	let view = $state<'chart' | 'table'>('chart');

	const hasError = $derived(hasErrorText(error));
	const isEmpty = $derived(points.length === 0);
	const canToggle = $derived(!loading && !isEmpty && !hasError);
	const numberText = $derived(formatValue ?? ((value: number) => value.toLocaleString(locale)));

	// The table lists every period, gaps included. The chart draws the rows of its gap policy.
	const complete = $derived(isEmpty ? null : timeSeriesOf(points, { gapPolicy: 'break', formatTick }));
	const drawn = $derived.by(() => {
		checkSeriesCount(series.length);
		return isEmpty ? null : timeSeriesOf(points, { gapPolicy, formatTick });
	});

	const tickLabels = $derived(new Map((drawn?.ticks ?? []).map((tick) => [tick.time, tick.label])));
	const tickTimes = $derived((drawn?.ticks ?? []).map((tick) => tick.time));
	const chartRows = $derived((drawn?.rows ?? []).map((row) => ({ time: row.time, gap: row.gap, values: row.values })));

	function seriesColor(index: number, colorVar?: string): string {
		if (colorVar !== undefined) return colorVar;
		return `var(--chart-${(index % paletteSize) + 1})`;
	}

	const chartConfig = $derived<ChartConfig>(
		Object.fromEntries(
			series.map((entry, index) => [entry.key, { label: entry.label, color: seriesColor(index, entry.colorVar) }]),
		),
	);

	const layerSeries = $derived(
		series.map((entry, index) => ({
			key: entry.key,
			label: entry.label,
			value: (row: { values: Record<string, number> | null }) => row.values?.[entry.key] ?? null,
			color: seriesColor(index, entry.colorVar),
		})),
	);

	// Ticks and tooltips read the day as the consumer formats a day.
	function dayOf(time: number | Date): string {
		return new Date(time).toISOString().slice(0, 10);
	}

	const chartLabel = $derived(chartTextAlternative(title, series.map((entry) => entry.label)));
	const valueKeys = $derived(series.map((entry) => entry.key));

	function valueText(row: TimeSeriesRow, key: string): string {
		const value = row.values?.[key];
		return value === undefined ? labels.noValue : numberText(value);
	}
</script>

{#snippet headerActions()}
	{#if canToggle}
		<ToggleGroup.Root
			type="single"
			variant="outline"
			size="sm"
			aria-label={labels.viewGroup}
			value={view}
			onValueChange={(value) => {
				view = selectGroupValue(viewOptions, value, view);
			}}
		>
			<ToggleGroup.Item value="chart" aria-label={labels.chartView} class="min-h-8">
				<ChartColumn class="size-4" aria-hidden="true" />
				<span class="hidden @md:inline">{labels.chartView}</span>
			</ToggleGroup.Item>
			<ToggleGroup.Item value="table" aria-label={labels.tableView} class="min-h-8">
				<Table2 class="size-4" aria-hidden="true" />
				<span class="hidden @md:inline">{labels.tableView}</span>
			</ToggleGroup.Item>
		</ToggleGroup.Root>
	{/if}
{/snippet}

{#snippet frameState()}
	{#if loading}
		<div role="status" class="h-64">
			<span class="sr-only">{labels.loading}</span>
			<Skeleton class="h-full w-full" aria-hidden="true" />
		</div>
	{:else if hasError}
		<div class="flex h-64 flex-col justify-center">
			<Empty.Root>
				<Empty.Header>
					<Empty.Media variant="icon">
						<TriangleAlertIcon class="size-4" aria-hidden="true" />
					</Empty.Media>
					<Empty.Title>{labels.errorTitle}</Empty.Title>
					<Empty.Description>{error}</Empty.Description>
				</Empty.Header>
				{#if onRetry !== undefined}
					<Empty.Content>
						<Button.Root variant="outline" size="sm" class="min-h-8" onclick={onRetry}>{labels.retry}</Button.Root>
					</Empty.Content>
				{/if}
			</Empty.Root>
		</div>
	{:else}
		<div class="flex h-64 flex-col justify-center">
			<Empty.Root>
				<Empty.Header>
					<Empty.Media variant="icon">
						<Inbox class="size-4" aria-hidden="true" />
					</Empty.Media>
					<Empty.Title>{labels.empty}</Empty.Title>
				</Empty.Header>
			</Empty.Root>
		</div>
	{/if}
{/snippet}

{#snippet referenceLineMarks()}
	{#if referenceLine !== undefined}
		<Rule y={referenceLine.value} style="stroke: var(--muted-foreground); stroke-width: 1.5px; stroke-dasharray: 4 4" />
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
		{#if canToggle}
			<Card.Action
				class="col-start-1 row-span-1 row-start-3 mt-2 justify-self-start @md/card-header:col-start-2 @md/card-header:row-span-2 @md/card-header:row-start-1 @md/card-header:mt-0 @md/card-header:justify-self-end"
			>
				{@render headerActions()}
			</Card.Action>
		{/if}
	</Card.Header>
	<Card.Content aria-busy={loading}>
		{#if loading || hasError || isEmpty || drawn === null || complete === null}
			{@render frameState()}
		{:else if view === 'table'}
			<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
			<div role="region" tabindex="0" aria-label={title} class="overflow-x-auto overflow-y-hidden">
				<Table.Root>
					<Table.Header>
						<Table.Row>
							<Table.Head>{labels.dateHeader}</Table.Head>
							{#each series as entry (entry.key)}
								<Table.Head class="text-end">{entry.label}</Table.Head>
							{/each}
						</Table.Row>
					</Table.Header>
					<Table.Body>
						{#each complete.rows as row (row.date)}
							<Table.Row>
								<Table.Cell>{formatTick(row.date, 'days')}</Table.Cell>
								{#each valueKeys as key (key)}
									<Table.Cell class="text-end tabular-nums">{valueText(row, key)}</Table.Cell>
								{/each}
							</Table.Row>
						{/each}
					</Table.Body>
				</Table.Root>
			</div>
		{:else}
			{#if series.length > 1 || referenceLine !== undefined}
				<div class="mb-3 flex flex-wrap items-center gap-4 text-xs text-muted-foreground">
					{#each series as entry, index (entry.key)}
						<span class="inline-flex items-center gap-1.5">
							<span
								class="size-2.5 rounded-full"
								style="background-color: {seriesColor(index, entry.colorVar)}"
								aria-hidden="true"
							></span>
							{entry.label}
						</span>
					{/each}
					{#if referenceLine !== undefined}
						<span class="inline-flex items-center gap-1.5">
							<span class="h-px w-3 bg-muted-foreground" aria-hidden="true"></span>
							{referenceLine.label}: {numberText(referenceLine.value)}
						</span>
					{/if}
				</div>
			{/if}
			<div role="img" aria-label={chartLabel}>
				<Chart.Container config={chartConfig} class="h-64 w-full">
					{#if kind === 'area'}
						<AreaChart
							data={chartRows}
							x="time"
							series={layerSeries}
							padding={{ left: 48, right: 28, top: 8, bottom: 32 }}
							props={{
								area: { defined: (row: { gap: boolean }) => !row.gap, fillOpacity: 0.2 },
								xAxis: { ticks: tickTimes, format: (value: number) => tickLabels.get(value) ?? '', tickOcclusion: true, tickLabelProps: { dy: 8 } },
							}}
							aboveMarks={referenceLineMarks}
						>
							{#snippet tooltip()}
								<Chart.Tooltip labelFormatter={(value) => formatTick(dayOf(value), 'days')} />
							{/snippet}
						</AreaChart>
					{:else}
						<LineChart
							data={chartRows}
							x="time"
							series={layerSeries}
							padding={{ left: 48, right: 28, top: 8, bottom: 32 }}
							props={{
								spline: { defined: (row: { gap: boolean }) => !row.gap },
								xAxis: { ticks: tickTimes, format: (value: number) => tickLabels.get(value) ?? '', tickOcclusion: true, tickLabelProps: { dy: 8 } },
							}}
							aboveMarks={referenceLineMarks}
						>
							{#snippet tooltip()}
								<Chart.Tooltip labelFormatter={(value) => formatTick(dayOf(value), 'days')} />
							{/snippet}
						</LineChart>
					{/if}
				</Chart.Container>
			</div>
		{/if}
	</Card.Content>
</Card.Root>
