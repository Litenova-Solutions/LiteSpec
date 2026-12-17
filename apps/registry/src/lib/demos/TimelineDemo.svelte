<script lang="ts">
	import Timeline, { type TimelineEntry, type TimelineLabels } from '#blocks/Timeline.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const dutch = $derived(locale.startsWith('nl'));
	const itemLocale = $derived(dutch ? 'nl-NL' : 'en-GB');

	const labelsEn: TimelineLabels = {
		title: 'Activity',
		order: { 'newest-first': 'Newest first', 'oldest-first': 'Oldest first' },
		tones: { neutral: 'Neutral', info: 'Info', positive: 'Done', caution: 'Attention', destructive: 'Failed' },
		empty: { title: 'No activity yet', description: 'Changes to this expense appear here.' },
		error: { title: 'Activity did not load', description: 'Try again in a moment.', retry: 'Try again' },
		loading: 'Loading activity',
		more: 'Show earlier activity',
		by: (actor) => `by ${actor}`
	};

	const labelsNl: TimelineLabels = {
		title: 'Activiteit',
		order: { 'newest-first': 'Nieuwste eerst', 'oldest-first': 'Oudste eerst' },
		tones: { neutral: 'Neutraal', info: 'Info', positive: 'Gereed', caution: 'Aandacht', destructive: 'Mislukt' },
		empty: { title: 'Nog geen activiteit', description: 'Wijzigingen aan deze declaratie verschijnen hier.' },
		error: { title: 'Activiteit laadde niet', description: 'Probeer het zo nog eens.', retry: 'Opnieuw proberen' },
		loading: 'Activiteit laden',
		more: 'Eerdere activiteit tonen',
		by: (actor) => `door ${actor}`
	};

	const labels = $derived(dutch ? labelsNl : labelsEn);

	// Oldest first. The list shows the newest entries and More reveals earlier ones.
	const history = $derived<TimelineEntry[]>([
		{ id: 'c0', at: '2026-12-09T18:00:00+01:00', actor: 'Marieke van der Berg-Jansen-Hoekstra', title: 'Created', tone: 'neutral' },
		{ id: 'c1', at: '2026-12-09T18:20:00+01:00', actor: 'Ava Brandt', title: 'Draft saved', tone: 'neutral' },
		{
			id: 'e1',
			at: '2026-12-10T09:30:00+01:00',
			actor: 'Ava Brandt',
			title: 'Submitted',
			detail: stress
				? 'Travel to the client site in Utrecht, three receipts for train, lunch and one hotel night, with the trip reason written out in full'
				: 'Travel to the client site, three receipts',
			tone: 'neutral'
		},
		{ id: 'e2', at: '2026-12-10T16:12:00+01:00', actor: 'Ava Brandt', title: 'Receipt attached', tone: 'info' },
		{
			id: 'e3',
			at: '2026-12-11T10:00:00+01:00',
			actor: 'Sam Okafor',
			title: 'Returned for a missing receipt',
			detail: 'The hotel receipt does not show the room night',
			tone: 'caution'
		},
		{
			id: 'e4',
			at: '2026-12-11T14:05:00+01:00',
			actor: 'Sam Okafor',
			title: 'Approved by a manager after the hotel receipt was checked against the trip policy for the Utrecht visit',
			tone: 'positive'
		},
		{
			id: 'e5',
			at: '2026-12-12T08:00:00+01:00',
			actor: 'Payments service',
			title: 'Payment failed',
			detail: 'The bank rejected the transfer',
			tone: 'destructive'
		},
		{
			id: 'e6',
			at: '2026-12-12T09:15:00+01:00',
			actor: 'Payments service',
			title: 'Reimbursed',
			tone: 'positive',
			href: '#reimbursed'
		}
	]);

	let shown = $state(6);
	let retries = $state(0);

	const visible = $derived(history.slice(Math.max(0, history.length - shown)));
	const hasMore = $derived(shown < history.length);
</script>

<div class="space-y-8">
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Newest first, by day, with More</p>
		<Timeline
			entries={visible}
			order="newest-first"
			momentPattern="one-form-per-table-with-the-zone-stated-once"
			locale={itemLocale}
			{labels}
			groupByDay
			{hasMore}
			onMore={() => (shown += 2)}
		/>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Oldest first, a time with its zone on every value</p>
		<Timeline
			entries={history.slice(2)}
			order="oldest-first"
			momentPattern="a-time-with-the-zone-on-every-value"
			locale={itemLocale}
			{labels}
		/>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Loading</p>
		<Timeline entries={[]} momentPattern="one-form-per-table-with-the-zone-stated-once" locale={itemLocale} {labels} state="loading" />
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Empty</p>
		<Timeline entries={[]} momentPattern="one-form-per-table-with-the-zone-stated-once" locale={itemLocale} {labels} state="empty" />
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Error</p>
		<Timeline
			entries={[]}
			momentPattern="one-form-per-table-with-the-zone-stated-once"
			locale={itemLocale}
			{labels}
			state="error"
			onRetry={() => (retries += 1)}
		/>
		{#if retries > 0}
			<p class="text-sm" aria-live="polite">{dutch ? 'Opnieuw geprobeerd' : 'Retry pressed'}</p>
		{/if}
	</div>
</div>
