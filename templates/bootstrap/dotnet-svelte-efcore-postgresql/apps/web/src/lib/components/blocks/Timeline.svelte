<script lang="ts" module>
	import type { StatusTone } from './status-tone.js';
	import type { TimelineOrder } from './timeline-helpers.js';

	export type { TimelineEntry, TimelineOrder } from './timeline-helpers.js';

	export type TimelineState = 'ready' | 'loading' | 'empty' | 'error';

	// Every visible word the item draws. The consumer supplies them localized.
	export interface TimelineLabels {
		title: string;
		order: Record<TimelineOrder, string>;
		tones: Record<StatusTone, string>;
		empty: { title: string; description: string };
		error: { title: string; description: string; retry: string };
		loading: string;
		more: string;
		by: (actor: string) => string;
	}
</script>

<script lang="ts">
	import type { TimelineEntry } from './timeline-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import EmptyState from './EmptyState.svelte';
	import {
		firstNewIndexOf,
		groupTimelineByDay,
		sortTimelineEntries,
	} from './timeline-helpers.js';
	import { formatDay, formatMoment, momentZone, type MomentPattern } from './value-format.js';

	let {
		entries,
		order = 'newest-first',
		momentPattern,
		locale = 'en-GB',
		labels,
		state: itemState = 'ready',
		groupByDay = false,
		hasMore = false,
		onMore = undefined,
		onRetry = undefined,
		class: className = '',
	}: {
		// Immutable facts about one record. The item draws no edit or delete control.
		entries: readonly TimelineEntry[];
		order?: TimelineOrder | undefined;
		momentPattern: MomentPattern;
		locale?: string | undefined;
		labels: TimelineLabels;
		state?: TimelineState | undefined;
		// Draws one list per calendar day, each under its day label.
		groupByDay?: boolean | undefined;
		hasMore?: boolean | undefined;
		onMore?: (() => void) | undefined;
		onRetry?: (() => void) | undefined;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const orderId = `${uid}-order`;

	const sorted = $derived(sortTimelineEntries(entries, order));
	const groups = $derived(groupTimelineByDay(sorted));
	// The zone is stated once above the list when every entry shares it. Grouped by day, the time drops the date, so the zone is always stated once there.
	const zoneStatedOnce = $derived(groupByDay || momentPattern === 'one-form-per-table-with-the-zone-stated-once');
	const sharedZone = $derived(zoneStatedOnce ? momentZone(sorted.map((entry) => entry.at)) : null);
	const tonesWithWord: StatusTone[] = ['info', 'positive', 'caution', 'destructive'];
	const markerClass: Record<StatusTone, string> = {
		neutral: 'bg-muted-foreground',
		info: 'bg-status-info-fg',
		positive: 'bg-status-positive-fg',
		caution: 'bg-status-caution-fg',
		destructive: 'bg-status-destructive-fg',
	};

	let section: HTMLElement | undefined = $state();
	// The ids drawn before More was pressed. The first entry not in this set takes focus once the entries load.
	let drawnBeforeMore: Set<string> | null = null;

	function timeText(at: string): string {
		if (groupByDay) {
			// The day label carries the date. The time keeps its zone only when the entries do not share one.
			return sharedZone === null
				? formatMoment(at, 'a-time-with-the-zone-on-every-value', locale)
				: formatMoment(at, 'grouped-by-day-so-the-column-is-the-day', locale);
		}
		return formatMoment(at, momentPattern, locale);
	}

	function pressMore() {
		drawnBeforeMore = new Set(sorted.map((entry) => entry.id));
		onMore?.();
	}

	$effect(() => {
		const ids = sorted.map((entry) => entry.id);
		if (drawnBeforeMore === null) return;
		const index = firstNewIndexOf(ids, drawnBeforeMore);
		drawnBeforeMore = null;
		if (index < 0) return;
		const target = ids[index];
		if (target === undefined) return;
		const element = section?.querySelector<HTMLElement>(`[data-entry-id="${CSS.escape(target)}"]`);
		element?.focus();
	});
</script>

{#snippet entryRow(entry: TimelineEntry)}
	{@const tone = entry.tone ?? 'neutral'}
	<li data-entry-id={entry.id} tabindex="-1" class="grid grid-cols-[auto_minmax(0,1fr)] gap-x-3 py-3 focus:outline-none">
		<span aria-hidden="true" class={cn('mt-2 size-2.5 rounded-full', markerClass[tone])}></span>
		<div class="min-w-0 space-y-1">
			<p class="flex min-w-0 flex-wrap items-baseline gap-x-2 break-words">
				{#if entry.href !== undefined}
					<a href={entry.href} class="font-medium underline-offset-4 hover:underline">{entry.title}</a>
				{:else}
					<span class="font-medium">{entry.title}</span>
				{/if}
				{#if tonesWithWord.includes(tone)}
					<span class="text-sm text-muted-foreground">{labels.tones[tone]}</span>
				{/if}
			</p>
			<p class="flex flex-wrap items-baseline gap-x-2 text-sm text-muted-foreground">
				<time datetime={entry.at}>{timeText(entry.at)}</time>
				{#if entry.actor !== undefined}
					<span class="break-words">{labels.by(entry.actor)}</span>
				{/if}
			</p>
			{#if entry.detail !== undefined && entry.detail !== ''}
				<p class="text-sm break-words">{entry.detail}</p>
			{/if}
		</div>
	</li>
{/snippet}

<section bind:this={section} aria-label={labels.title} aria-busy={itemState === 'loading'} class={cn('@container min-w-0', className)}>
	{#if itemState === 'loading'}
		<span class="sr-only">{labels.loading}</span>
		<div class="space-y-3" aria-hidden="true">
			<Skeleton class="h-4 w-3/4" />
			<Skeleton class="h-4 w-1/2" />
			<Skeleton class="h-4 w-2/3" />
		</div>
	{:else if itemState === 'error'}
		<div class="space-y-2">
			<p class="font-medium">{labels.error.title}</p>
			<p class="text-sm text-muted-foreground break-words">{labels.error.description}</p>
			{#if onRetry !== undefined}
				<Button variant="outline" size="sm" class="min-h-11 @md:min-h-8" onclick={() => onRetry?.()}>{labels.error.retry}</Button>
			{/if}
		</div>
	{:else if itemState === 'empty' || entries.length === 0}
		<EmptyState density="compact" title={labels.empty.title} description={labels.empty.description} />
	{:else}
		{#if sharedZone !== null}
			<p class="mb-2 text-sm text-muted-foreground">{sharedZone}</p>
		{/if}
		<p id={orderId} class="sr-only">{labels.order[order]}</p>
		{#if groupByDay}
			<ol aria-describedby={orderId} class="divide-y">
				{#each groups as group (group.day)}
					<li class="py-2">
						<span class="block text-sm font-medium text-muted-foreground">{formatDay(group.day, locale)}</span>
						<ol class="divide-y">
							{#each group.entries as entry (entry.id)}
								{@render entryRow(entry)}
							{/each}
						</ol>
					</li>
				{/each}
			</ol>
		{:else}
			<ol aria-describedby={orderId} class="divide-y">
				{#each sorted as entry (entry.id)}
					{@render entryRow(entry)}
				{/each}
			</ol>
		{/if}
		{#if hasMore}
			<div class="pt-3">
				<Button variant="outline" size="sm" class="min-h-11 @md:min-h-8" onclick={pressMore}>{labels.more}</Button>
			</div>
		{/if}
	{/if}
</section>
