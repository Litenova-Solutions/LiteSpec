<script lang="ts" module>
	import type { StatusTone } from './status-tone.js';
	import type { CalendarItem, CalendarViewId, Weekday } from './calendar-helpers.js';

	export type { CalendarItem, CalendarViewId, Weekday };

	export type CalendarState = 'ready' | 'loading' | 'empty' | 'error';

	// Every visible word the item draws. The consumer supplies them localized. Dates are YYYY-MM-DD text.
	export interface CalendarLabels {
		title: string;
		viewGroup: string;
		views: Record<CalendarViewId, string>;
		previous: string;
		next: string;
		today: string;
		// The title of the period on screen, from its first and last day.
		period: (view: CalendarViewId, first: string, last: string) => string;
		// Seven names, Sunday first.
		weekdays: readonly string[];
		dayLabel: (date: string) => string;
		itemCount: (count: number) => string;
		more: (hidden: number) => string;
		allDay: string;
		continues: string;
		tones: Record<StatusTone, string>;
		empty: { title: string; description: string };
		error: { title: string; description: string };
		loading: string;
		noItems: string;
	}
</script>

<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import * as ToggleGroup from '#lib/components/ui/toggle-group/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import EmptyState from './EmptyState.svelte';
	import {
		daysFrom,
		itemsByDay,
		monthBoundsOf,
		monthGridOf,
		overflowOf,
		startDayOf,
		stepAnchor,
		timeTextOf,
		weekOf
	} from './calendar-helpers.js';

	let {
		items,
		view = $bindable('month'),
		anchor = $bindable(),
		today,
		weekStart = 1,
		timeZone,
		locale = 'en-GB',
		labels,
		state: itemState = 'ready',
		onSelect = undefined,
		maxItemsPerDay = 3,
		// The view a phone draws in place of the month grid. The swap is made by the container width, not a media query.
		phoneView = 'agenda',
		// The level of each agenda day heading. Without one the day is a paragraph, since a calendar is not a page.
		headingLevel = undefined,
		class: className = ''
	}: {
		items: readonly CalendarItem[];
		view?: CalendarViewId | undefined;
		// Any date in the period: the month, the week or the first agenda day.
		anchor: string;
		// The current day, read from the page. The item reads no clock.
		today: string;
		weekStart?: Weekday | undefined;
		timeZone: string;
		locale?: string | undefined;
		labels: CalendarLabels;
		state?: CalendarState | undefined;
		onSelect?: ((item: CalendarItem) => void) | undefined;
		maxItemsPerDay?: number | undefined;
		phoneView?: 'agenda' | 'month' | undefined;
		headingLevel?: 2 | 3 | 4 | 5 | 6 | undefined;
		class?: string | undefined;
	} = $props();

	const viewIds: CalendarViewId[] = ['month', 'week', 'agenda'];
	const weekdayOrder = $derived(Array.from({ length: 7 }, (_, index) => ((weekStart + index) % 7) as Weekday));
	const grid = $derived(monthGridOf(anchor, weekStart));
	const monthDays = $derived(grid.flat().filter((cell) => cell.inMonth).map((cell) => cell.date));
	const weekDays = $derived(weekOf(anchor, weekStart));
	const agendaDays = $derived(view === 'month' ? monthDays : view === 'week' ? weekDays : daysFrom(anchor, 7));
	const period = $derived.by(() => {
		const first = agendaDays[0] ?? anchor;
		const last = agendaDays[agendaDays.length - 1] ?? anchor;
		if (view === 'month') {
			const bounds = monthBoundsOf(anchor);
			return labels.period(view, bounds.first, bounds.last);
		}
		return labels.period(view, first, last);
	});
	const everyDay = $derived([...new Set([...monthDays, ...weekDays, ...agendaDays])]);
	const byDay = $derived(itemsByDay(items, everyDay, timeZone));
	const phoneAgenda = $derived(view === 'month' && phoneView === 'agenda');
	const agendaWithItems = $derived(agendaDays.filter((day) => (byDay.get(day)?.length ?? 0) > 0));
	const headingTag = $derived(headingLevel === undefined ? undefined : (`h${headingLevel}` as const));
	const markerClass: Record<StatusTone, string> = {
		neutral: 'bg-muted-foreground',
		info: 'bg-status-info-fg',
		positive: 'bg-status-positive-fg',
		caution: 'bg-status-caution-fg',
		destructive: 'bg-status-destructive-fg'
	};

	function selectView(value: string) {
		if (viewIds.includes(value as CalendarViewId)) view = value as CalendarViewId;
	}

	// "+N more" opens its day in the agenda, which starts on that day.
	function openDay(day: string) {
		anchor = day;
		view = 'agenda';
	}

	function cellName(day: string, count: number): string {
		return count > 0 ? `${labels.dayLabel(day)}, ${labels.itemCount(count)}` : labels.dayLabel(day);
	}

	// The time of an item on the day it starts; a later day of a multi-day item says that it continues.
	function leadOf(item: CalendarItem, day: string): string {
		const startsHere = startDayOf(item, timeZone) === day;
		if (!startsHere) return labels.continues;
		return item.allDay === true ? labels.allDay : timeTextOf(item.start, timeZone, locale);
	}
</script>

{#snippet itemLine(item: CalendarItem, day: string)}
	{@const tone = item.tone ?? 'neutral'}
	<span class="flex min-w-0 flex-wrap items-baseline gap-x-2 break-words">
		<span class="text-muted-foreground">{leadOf(item, day)}</span>
		<span aria-hidden="true" class={cn('size-2 shrink-0 self-center rounded-full', markerClass[tone])}></span>
		{#if item.href !== undefined}
			<a href={item.href} class="inline-flex min-h-6 items-center font-medium underline-offset-4 hover:underline">{item.title}</a>
		{:else if onSelect !== undefined}
			<button type="button" class="inline-flex min-h-6 items-center font-medium text-start underline-offset-4 hover:underline" onclick={() => onSelect?.(item)}>{item.title}</button>
		{:else}
			<span class="font-medium">{item.title}</span>
		{/if}
		{#if tone !== 'neutral'}
			<span class="text-muted-foreground">{labels.tones[tone]}</span>
		{/if}
	</span>
{/snippet}

{#snippet dayCell(day: string, inMonth: boolean)}
	{@const dayItems = byDay.get(day) ?? []}
	{@const overflow = overflowOf(dayItems, maxItemsPerDay)}
	<td aria-label={cellName(day, dayItems.length)} class={cn('min-w-0 border p-1 align-top', !inMonth && 'bg-muted/40 text-muted-foreground')}>
		<span class="block text-end text-sm" aria-hidden="true">{Number(day.slice(8))}</span>
		<ul class="space-y-1">
			{#each overflow.shown as item (item.id)}
				<li>{@render itemLine(item, day)}</li>
			{/each}
			{#if overflow.hidden > 0}
				<li>
					<Button variant="link" size="sm" class="min-h-11 px-0 @md:min-h-8" onclick={() => openDay(day)}>{labels.more(overflow.hidden)}</Button>
				</li>
			{/if}
		</ul>
	</td>
{/snippet}

<section aria-label={labels.title} aria-busy={itemState === 'loading'} class={cn('@container min-w-0 space-y-3', className)}>
	<div class="flex flex-wrap items-center justify-between gap-tight">
		<div class="flex flex-wrap items-center gap-tight">
			<Button variant="outline" size="sm" class="min-h-11 @md:min-h-8" onclick={() => (anchor = stepAnchor(anchor, view, -1))}>{labels.previous}</Button>
			<Button variant="outline" size="sm" class="min-h-11 @md:min-h-8" onclick={() => (anchor = stepAnchor(anchor, view, 1))}>{labels.next}</Button>
			<Button variant="outline" size="sm" class="min-h-11 @md:min-h-8" onclick={() => (anchor = today)}>{labels.today}</Button>
			<p class="font-medium" aria-live="polite">{period}</p>
		</div>
		<ToggleGroup.Root type="single" variant="outline" size="sm" aria-label={labels.viewGroup} value={view} onValueChange={selectView}>
			{#each viewIds as id (id)}
				<ToggleGroup.Item value={id} class="min-h-11 @md:min-h-8">{labels.views[id]}</ToggleGroup.Item>
			{/each}
		</ToggleGroup.Root>
	</div>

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
			<p class="text-sm break-words text-muted-foreground">{labels.error.description}</p>
		</div>
	{:else if itemState === 'empty'}
		<EmptyState density="compact" title={labels.empty.title} description={labels.empty.description} />
	{:else}
		{#if view === 'week'}
			<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
			<!-- A focusable region: the paired overflow-x scroll container must be reachable by keyboard. -->
			<div class="overflow-x-auto overflow-y-hidden" role="region" tabindex="0" aria-label={period}>
				<table class="w-full min-w-[42rem] table-fixed border-collapse text-sm">
					<caption class="sr-only">{period}</caption>
					<thead>
						<tr>
							{#each weekDays as day (day)}
								<th scope="col" class="border p-1 text-start font-medium">{labels.dayLabel(day)}</th>
							{/each}
						</tr>
					</thead>
					<tbody>
						<tr>
							{#each weekDays as day (day)}
								{@render dayCell(day, true)}
							{/each}
						</tr>
					</tbody>
				</table>
			</div>
		{/if}

		{#if view === 'month'}
			<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
			<!-- A focusable region: the paired overflow-x scroll container must be reachable by keyboard. -->
			<div
				class={cn('overflow-x-auto overflow-y-hidden', phoneAgenda && 'hidden @md:block')}
				role="region"
				tabindex="0"
				aria-label={period}
			>
				<table class="w-full table-fixed border-collapse text-sm">
					<caption class="sr-only">{period}</caption>
					<thead>
						<tr>
							{#each weekdayOrder as weekday (weekday)}
								<th scope="col" class="border p-1 text-start font-medium">{labels.weekdays[weekday]}</th>
							{/each}
						</tr>
					</thead>
					<tbody>
						{#each grid as week, index (index)}
							<tr>
								{#each week as cell (cell.date)}
									{@render dayCell(cell.date, cell.inMonth)}
								{/each}
							</tr>
						{/each}
					</tbody>
				</table>
			</div>
		{/if}

		{#if view === 'agenda' || phoneAgenda}
			<div class={cn(phoneAgenda && '@md:hidden')}>
				{#if agendaWithItems.length === 0}
					<p class="text-sm text-muted-foreground">{labels.noItems}</p>
				{:else}
					<div class="space-y-4">
						{#each agendaWithItems as day (day)}
							<section aria-label={labels.dayLabel(day)} class="space-y-1">
								{#if headingTag === undefined}
									<p class="font-medium">{labels.dayLabel(day)}</p>
								{:else}
									<svelte:element this={headingTag} class="font-medium">{labels.dayLabel(day)}</svelte:element>
								{/if}
								<ol class="divide-y">
									{#each byDay.get(day) ?? [] as item (item.id)}
										<li class="py-2">{@render itemLine(item, day)}</li>
									{/each}
								</ol>
							</section>
						{/each}
					</div>
				{/if}
			</div>
		{/if}
	{/if}
</section>
