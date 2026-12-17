<script lang="ts">
	import CalendarView, {
		type CalendarItem,
		type CalendarLabels,
		type CalendarViewId
	} from '#blocks/CalendarView.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const dutch = $derived(locale.startsWith('nl'));
	const itemLocale = $derived(dutch ? 'nl-NL' : 'en-GB');
	const today = '2026-12-10';

	function dayLabelOf(activeLocale: string) {
		return (date: string) =>
			new Intl.DateTimeFormat(activeLocale, { timeZone: 'UTC', weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }).format(
				new Date(`${date}T00:00:00Z`)
			);
	}

	function monthTitleOf(activeLocale: string) {
		return (date: string) =>
			new Intl.DateTimeFormat(activeLocale, { timeZone: 'UTC', month: 'long', year: 'numeric' }).format(new Date(`${date}T00:00:00Z`));
	}

	const labelsEn: CalendarLabels = {
		title: 'Calendar',
		viewGroup: 'View',
		views: { month: 'Month', week: 'Week', agenda: 'Agenda' },
		previous: 'Previous',
		next: 'Next',
		today: 'Today',
		period: (view, first, last) =>
			view === 'month'
				? monthTitleOf('en-GB')(first)
				: `${dayLabelOf('en-GB')(first)} to ${dayLabelOf('en-GB')(last)}`,
		weekdays: ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'],
		dayLabel: dayLabelOf('en-GB'),
		itemCount: (count) => (count === 1 ? '1 item' : `${count} items`),
		more: (hidden) => `+${hidden} more`,
		allDay: 'All day',
		continues: 'Continues',
		tones: { neutral: 'Neutral', info: 'Info', positive: 'Done', caution: 'Attention', destructive: 'Overdue' },
		empty: { title: 'Nothing dated yet', description: 'Dated items for this period appear here.' },
		error: { title: 'Dates did not load', description: 'Try again in a moment.' },
		loading: 'Loading dates',
		noItems: 'No dated items in this period.'
	};

	const labelsNl: CalendarLabels = {
		title: 'Agenda',
		viewGroup: 'Weergave',
		views: { month: 'Maand', week: 'Week', agenda: 'Lijst' },
		previous: 'Vorige',
		next: 'Volgende',
		today: 'Vandaag',
		period: (view, first, last) =>
			view === 'month' ? monthTitleOf('nl-NL')(first) : `${dayLabelOf('nl-NL')(first)} t/m ${dayLabelOf('nl-NL')(last)}`,
		weekdays: ['zo', 'ma', 'di', 'wo', 'do', 'vr', 'za'],
		dayLabel: dayLabelOf('nl-NL'),
		itemCount: (count) => (count === 1 ? '1 item' : `${count} items`),
		more: (hidden) => `+${hidden} meer`,
		allDay: 'Hele dag',
		continues: 'Loopt door',
		tones: { neutral: 'Neutraal', info: 'Info', positive: 'Gereed', caution: 'Aandacht', destructive: 'Vervallen' },
		empty: { title: 'Nog geen datums', description: 'Datums voor deze periode verschijnen hier.' },
		error: { title: 'Datums laadden niet', description: 'Probeer het zo nog eens.' },
		loading: 'Datums laden',
		noItems: 'Geen datums in deze periode.'
	};

	const labels = $derived(dutch ? labelsNl : labelsEn);

	// Library events and Claimwick reimbursement dates: all-day and multi-day items, several items on one day, a timed item with no end, and a timed item that ends at midnight.
	const items = $derived<CalendarItem[]>([
		{
			id: 'lib-reading',
			title: stress ? 'Reading group: the winter novels shortlist, with the session on translated fiction' : 'Reading group',
			start: '2026-12-03T18:30:00+01:00',
			end: '2026-12-03T20:00:00+01:00',
			tone: 'info',
			href: '#reading-group'
		},
		{ id: 'lib-exhibition', title: 'Exhibition open', start: '2026-12-05T00:00:00+01:00', end: '2026-12-07T00:00:00+01:00' },
		{ id: 'lib-closed', title: 'Lending desk closed', start: '2026-12-24', end: '2026-12-26', allDay: true, tone: 'caution' },
		{ id: 'exp-trip', title: 'Trip to Utrecht', start: '2026-12-08', end: '2026-12-10', allDay: true, tone: 'info', href: '#trip' },
		{ id: 'exp-due', title: 'Reimbursement due', start: '2026-12-10', allDay: true, tone: 'destructive', href: '#reimbursement' },
		{ id: 'lib-talk', title: 'Author talk', start: '2026-12-10T19:00:00+01:00', end: '2026-12-10T20:30:00+01:00', href: '#author-talk' },
		{ id: 'exp-statement', title: 'Card statement closes', start: '2026-12-10T23:00:00+01:00' },
		{ id: 'exp-receipts', title: 'Receipts due for November', start: '2026-12-15T09:00:00+01:00', tone: 'caution' },
		{ id: 'exp-run', title: 'Payment run', start: '2026-12-17', allDay: true, tone: 'positive' }
	]);

	const sydney: CalendarItem[] = [
		{ id: 'tz-kickoff', title: 'Kickoff call with the Sydney office', start: '2026-12-10T14:30:00Z', end: '2026-12-10T15:30:00Z', tone: 'info' }
	];

	const leap: CalendarItem[] = [{ id: 'leap-lease', title: 'Lease renewal date', start: '2028-02-29', allDay: true, tone: 'caution' }];

	let monthView = $state<CalendarViewId>('month');
	let monthAnchor = $state('2026-12-10');
	let selected = $state('');
</script>

<div class="space-y-10">
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Month, Monday first, two items a day and +N more; Europe/Amsterdam</p>
		<CalendarView
			{items}
			bind:view={monthView}
			bind:anchor={monthAnchor}
			{today}
			weekStart={1}
			timeZone="Europe/Amsterdam"
			locale={itemLocale}
			{labels}
			maxItemsPerDay={2}
			onSelect={(item) => (selected = item.title)}
		/>
		{#if selected !== ''}
			<p class="text-sm" aria-live="polite">{dutch ? 'Gekozen' : 'Selected'}: {selected}</p>
		{/if}
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Week, Sunday first</p>
		<CalendarView {items} view="week" anchor="2026-12-09" today={today} weekStart={0} timeZone="Europe/Amsterdam" locale={itemLocale} {labels} maxItemsPerDay={3} />
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Agenda, days under a heading, the time of each item</p>
		<CalendarView {items} view="agenda" anchor="2026-12-08" today={today} weekStart={1} timeZone="Europe/Amsterdam" locale={itemLocale} {labels} headingLevel={3} />
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Other time zone, Australia/Sydney: the call on 11 December, not 10 December</p>
		<CalendarView items={sydney} anchor="2026-12-10" today={today} weekStart={1} timeZone="Australia/Sydney" locale={itemLocale} {labels} />
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Leap month, February 2028, week starting Sunday</p>
		<CalendarView items={leap} anchor="2028-02-10" today={today} weekStart={0} timeZone="Europe/Amsterdam" locale={itemLocale} {labels} />
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Empty month, ready with no items</p>
		<CalendarView items={[]} anchor="2026-07-01" today={today} weekStart={1} timeZone="Europe/Amsterdam" locale={itemLocale} {labels} />
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Loading</p>
		<CalendarView items={[]} anchor="2026-12-01" today={today} timeZone="Europe/Amsterdam" locale={itemLocale} {labels} state="loading" />
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Error</p>
		<CalendarView items={[]} anchor="2026-12-01" today={today} timeZone="Europe/Amsterdam" locale={itemLocale} {labels} state="error" />
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Empty</p>
		<CalendarView items={[]} anchor="2026-12-01" today={today} timeZone="Europe/Amsterdam" locale={itemLocale} {labels} state="empty" />
	</div>
</div>
