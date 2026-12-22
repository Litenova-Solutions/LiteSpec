<script lang="ts" module>
	import type { CapacityState } from './capacity-helpers.js';
	import type { CapacityEntry, CapacityThresholds } from './capacity-helpers.js';

	export type { CapacityEntry, CapacityState, CapacityThresholds };

	// Words the item draws. The consumer supplies them localized; the functions take the whole numbers and draw the text.
	export type CapacityMeterLabels = {
		// Accessible name of the region. It is not drawn.
		caption: string;
		// Text of the used count against the capacity, such as 18 of 20 used.
		used: (used: number, capacity: number) => string;
		// Text of the held count, drawn when an entry names one.
		held: (held: number) => string;
		// Text of the room left.
		remaining: (remaining: number) => string;
		// Word of each state, drawn beside the bar so the state never rests on colour alone.
		states: Record<CapacityState, string>;
		// Name of the summary row.
		total: string;
		loading: string;
		empty: string;
		error: string;
	};

	// Headings of the groups, by the key the grouping gives an entry.
	export type CapacityMeterGroups = {
		groupOf: (entry: CapacityEntry) => string;
		heading: (key: string) => string;
	};

	export type CapacityMeterDensity = 'default' | 'compact';
	export type CapacityMeterState = 'ready' | 'loading' | 'empty' | 'error';
</script>

<script lang="ts">
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import StatusBadge from './StatusBadge.svelte';
	import {
		DEFAULT_CAPACITY_THRESHOLDS,
		capacityStateOf,
		capacityToneOf,
		groupEntries,
		meterOf,
		remainingOf,
		segmentsOf,
		sumCapacity
	} from './capacity-helpers.js';

	let {
		entries,
		groups = undefined,
		thresholds = undefined,
		labels,
		density = 'default',
		state = 'ready',
		summary = false,
		class: className = ''
	}: {
		// The capacities in draw order.
		entries: readonly CapacityEntry[];
		// Headings the entries group under. Without it, the entries draw as one list.
		groups?: CapacityMeterGroups | undefined;
		// The near-full fraction. Defaults to nine tenths.
		thresholds?: CapacityThresholds | undefined;
		labels: CapacityMeterLabels;
		density?: CapacityMeterDensity | undefined;
		// The frame is the same in every state; ready with no entries draws the empty text.
		state?: CapacityMeterState | undefined;
		// Draws a total row over every entry.
		summary?: boolean | undefined;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const resolvedThresholds = $derived(thresholds ?? DEFAULT_CAPACITY_THRESHOLDS);
	const showEmpty = $derived(state === 'empty' || (state === 'ready' && entries.length === 0));
	const showEntries = $derived(state === 'ready' && entries.length > 0);
	const groupList = $derived(
		groups === undefined ? [{ key: '', entries: [...entries] }] : groupEntries(entries, groups.groupOf)
	);
	const totalEntry = $derived<CapacityEntry>({ id: 'total', label: labels.total, ...sumCapacity(entries) });
	const rowGap = $derived(density === 'compact' ? 'gap-2' : 'gap-4');
</script>

{#snippet meter(entry: CapacityEntry, labelId: string)}
	{@const current = capacityStateOf(entry, resolvedThresholds)}
	{@const widths = segmentsOf(entry)}
	{@const gauge = meterOf(entry)}
	{@const usedText = labels.used(entry.used, entry.capacity)}
	{@const heldText = entry.held === undefined ? '' : labels.held(entry.held)}
	{@const stateText = labels.states[current]}
	<li class={cn('grid min-w-0', density === 'compact' ? 'gap-1' : 'gap-2')}>
		<div class="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1">
			<p id={labelId} class="min-w-0 font-medium break-words">{entry.label}</p>
			<StatusBadge label={stateText} tone={capacityToneOf(current)} />
		</div>
		<div class="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1 text-sm tabular-nums">
			<p class="min-w-0 break-words">
				{usedText}{#if heldText !== ''}, {heldText}{/if}
			</p>
			<p class="text-muted-foreground min-w-0 break-words">{labels.remaining(remainingOf(entry))}</p>
		</div>
		<div
			role="meter"
			aria-labelledby={labelId}
			aria-valuemin={0}
			aria-valuemax={gauge.max}
			aria-valuenow={gauge.value}
			aria-valuetext={[usedText, heldText, stateText].filter((part) => part !== '').join(', ')}
			class={cn('flex w-full overflow-hidden rounded-full bg-muted', density === 'compact' ? 'h-1.5' : 'h-2.5')}
		>
			<div class="h-full bg-primary transition-[width] duration-300 motion-reduce:transition-none" style:width={`${widths.used}%`}></div>
			<div class="h-full border-s-2 border-background bg-primary/60 transition-[width] duration-300 motion-reduce:transition-none" style:width={`${widths.held}%`}></div>
		</div>
	</li>
{/snippet}

<section aria-label={labels.caption} class={cn('@container min-h-24 min-w-0', className)}>
	{#if state === 'loading'}
		<div aria-busy="true">
			<span class="sr-only">{labels.loading}</span>
			<div class="space-y-3" aria-hidden="true">
				<Skeleton class="h-4 w-full" />
				<Skeleton class="h-4 w-2/3" />
			</div>
		</div>
	{:else if state === 'error'}
		<p class="text-sm text-destructive" role="alert">{labels.error}</p>
	{:else if showEmpty}
		<p class="text-muted-foreground text-sm">{labels.empty}</p>
	{:else if showEntries}
		<div class={cn('grid', rowGap)}>
			{#if summary}
				<ul class={cn('grid', rowGap)}>
					{@render meter(totalEntry, `${uid}-total`)}
				</ul>
			{/if}
			{#each groupList as group, groupIndex (group.key + groupIndex)}
				<div class="grid gap-2">
					{#if groups !== undefined}
						<h3 class="text-sm font-semibold">{groups.heading(group.key)}</h3>
					{/if}
					<ul class={cn('grid', rowGap)}>
						{#each group.entries as entry (entry.id)}
							{@render meter(entry, `${uid}-${entries.indexOf(entry)}`)}
						{/each}
					</ul>
				</div>
			{/each}
		</div>
	{/if}
</section>
