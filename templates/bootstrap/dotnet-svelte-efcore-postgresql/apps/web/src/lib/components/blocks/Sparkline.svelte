<script lang="ts" module>
	import type { TrendWord } from './chart-recipe-helpers.js';

	// Words the sparkline draws. The consumer supplies them localized.
	export interface SparklineLabels {
		// The accessible name of the line: the first and last values as text, and the direction.
		summary: (first: string, last: string, trend: TrendWord) => string;
		loading: string;
		empty: string;
	}
</script>

<script lang="ts">
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import { hasErrorText } from './chart-helpers.js';
	import { sparklinePointsOf, trendWordOf } from './chart-recipe-helpers.js';

	// The box is 80 by 24 px at every state, so a sparkline does not move the row it sits in.
	const BOX_WIDTH = 80;
	const BOX_HEIGHT = 24;

	let {
		values,
		formatValue,
		labels,
		loading = false,
		error = null,
		class: className = '',
	}: {
		// The values in order, oldest first. Empty draws the empty label.
		values: readonly number[];
		// Text of a value, for the last value beside the line and for the accessible name.
		formatValue: (value: number) => string;
		labels: SparklineLabels;
		loading?: boolean | undefined;
		// Error text in place of the line. Null or empty means no error.
		error?: string | null | undefined;
		class?: string | undefined;
	} = $props();

	const hasError = $derived(hasErrorText(error));
	const points = $derived(sparklinePointsOf(values, BOX_WIDTH, BOX_HEIGHT));
	const first = $derived(values[0]);
	const last = $derived(values[values.length - 1]);
	const trend = $derived(trendWordOf(values));
	const summary = $derived(
		first === undefined || last === undefined
			? ''
			: labels.summary(formatValue(first), formatValue(last), trend),
	);
	const polyline = $derived(points.map((point) => `${point.x},${point.y}`).join(' '));
</script>

<span class={cn('inline-flex h-6 max-w-full items-center gap-2 whitespace-nowrap tabular-nums', className)}>
	{#if loading}
		<span role="status" class="inline-flex h-6 items-center">
			<span class="sr-only">{labels.loading}</span>
			<Skeleton class="h-4 w-20" aria-hidden="true" />
		</span>
	{:else if hasError}
		<span class="inline-flex h-6 min-w-0 items-center truncate text-sm text-destructive">{error}</span>
	{:else if values.length === 0}
		<span class="inline-flex h-6 items-center text-sm text-muted-foreground">{labels.empty}</span>
	{:else}
		<svg
			role="img"
			aria-label={summary}
			width={BOX_WIDTH}
			height={BOX_HEIGHT}
			viewBox="0 0 {BOX_WIDTH} {BOX_HEIGHT}"
			class="h-6 w-20 shrink-0 overflow-visible fill-none"
		>
			{#if points.length === 1}
				<circle cx={points[0]?.x} cy={points[0]?.y} r="2" style:fill="var(--chart-1)" />
			{:else}
				<polyline
					points={polyline}
					stroke-width="2"
					stroke-linejoin="round"
					stroke-linecap="round"
					style:stroke="var(--chart-1)"
				/>
			{/if}
		</svg>
		<span>{last === undefined ? '' : formatValue(last)}</span>
	{/if}
</span>
