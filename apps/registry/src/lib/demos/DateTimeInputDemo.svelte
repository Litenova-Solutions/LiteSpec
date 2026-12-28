<script lang="ts">
	import DateTimeInput, { type DateTimeInputLabels, type DateTimeZoneOption } from '#blocks/DateTimeInput.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const dutch = $derived(locale === 'nl');
	const words = $derived<DateTimeInputLabels>(
		dutch
			? {
					date: 'Datum',
					time: 'Tijd',
					zone: 'Tijdzone',
					calendar: 'Kalender openen',
					clear: 'Datum wissen',
					dateInvalid: 'Vul een echte datum in, zoals 2026-03-29.',
					incomplete: 'Vul zowel een datum als een tijd in.',
					resolved: 'Komt overeen met',
					gap: 'Deze tijd bestaat niet op deze dag in deze zone. Kies een andere tijd.',
					overlap: 'Deze tijd komt twee keer voor op deze dag. Kies welke u bedoelt.',
					earlier: 'Eerste keer',
					later: 'Tweede keer',
					timeWords: {
						invalid: 'Vul een geldige tijd in, zoals 09:30.',
						increase: 'Tijd vijftien minuten later',
						decrease: 'Tijd vijftien minuten eerder',
						am: 'a.m.',
						pm: 'p.m.'
					}
				}
			: {
					date: 'Date',
					time: 'Time',
					zone: 'Time zone',
					calendar: 'Open calendar',
					clear: 'Clear date',
					dateInvalid: 'Enter a real date, such as 2026-03-29.',
					incomplete: 'Enter both a date and a time.',
					resolved: 'Resolved to',
					gap: 'This time does not exist on this day in this zone. Choose another time.',
					overlap: 'This time happens twice on this day. Choose which one you mean.',
					earlier: 'First time',
					later: 'Second time',
					timeWords: {
						invalid: 'Enter a valid time, such as 09:30.',
						increase: 'Later by fifteen minutes',
						decrease: 'Earlier by fifteen minutes',
						am: 'am',
						pm: 'pm'
					}
				}
	);

	const zones = $derived<DateTimeZoneOption[]>([
		{ id: 'Europe/Amsterdam', label: 'Amsterdam' },
		{ id: 'America/New_York', label: 'New York' },
		{ id: 'UTC', label: 'UTC' }
	]);

	const entryFormats = { moment: 'a-time-with-the-zone-on-every-value' } as const;

	// The dispatch cutoff time of a Storefront shipment, set in Amsterdam.
	let reminderAt = $state<string | null>('2026-12-14T09:30:00+01:00');
	let reminderZone = $state('Europe/Amsterdam');

	// The start of a library event, set in New York and shown in 12 hours.
	let eventAt = $state<string | null>('2026-01-15T09:00:00-05:00');
	let eventZone = $state('America/New_York');

	// Empty, so typing 2026-03-29 and 02:30 shows the gap, which does not bind.
	let springAt = $state<string | null>(null);
	let springZone = $state('Europe/Amsterdam');

	// Empty, so typing 2026-10-25 and 02:30 offers the two instants of the repeated hour.
	let autumnAt = $state<string | null>(null);
	let autumnZone = $state('Europe/Amsterdam');

	// A caller's error text, and a locked field that keeps its value.
	let windowEnd = $state<string | null>('2026-12-14T11:00:00+01:00');
	let windowZone = $state('Europe/Amsterdam');
	let lockedAt = $state<string | null>('2026-12-14T08:15:00+01:00');
	let lockedZone = $state('Europe/Amsterdam');
</script>

<div class="max-w-2xl space-y-6">
	<DateTimeInput
		id="demo-dt-reminder"
		label={stress ? 'Send time for the reminder that goes to every approver of the expense report' : dutch ? 'Verzendtijd herinnering' : 'Reminder send time'}
		bind:value={reminderAt}
		bind:zone={reminderZone}
		zones={zones}
		labels={words}
		{entryFormats}
		locale={dutch ? 'nl' : 'en-GB'}
		minuteStep={15}
	/>

	<DateTimeInput
		id="demo-dt-event"
		label={dutch ? 'Begin evenement' : 'Event start'}
		bind:value={eventAt}
		bind:zone={eventZone}
		zones={zones}
		labels={words}
		{entryFormats}
		locale={dutch ? 'nl' : 'en-GB'}
		hour12
	/>

	<DateTimeInput
		id="demo-dt-spring"
		label={dutch ? 'Verzendtijd bij de zomertijd' : 'Send time on the day the clocks go forward'}
		bind:value={springAt}
		bind:zone={springZone}
		zones={zones}
		labels={words}
		{entryFormats}
		locale={dutch ? 'nl' : 'en-GB'}
	/>

	<DateTimeInput
		id="demo-dt-autumn"
		label={dutch ? 'Verzendtijd bij de wintertijd' : 'Send time on the day the clocks go back'}
		bind:value={autumnAt}
		bind:zone={autumnZone}
		zones={zones}
		labels={words}
		{entryFormats}
		locale={dutch ? 'nl' : 'en-GB'}
	/>

	<DateTimeInput
		id="demo-dt-window"
		label={dutch ? 'Einde venster' : 'Send window end'}
		bind:value={windowEnd}
		bind:zone={windowZone}
		zones={zones}
		labels={words}
		{entryFormats}
		locale={dutch ? 'nl' : 'en-GB'}
		error={dutch ? 'Het einde ligt voor het begin.' : 'The end is before the start.'}
	/>

	<DateTimeInput
		id="demo-dt-locked"
		label={dutch ? 'Vergrendelde tijd' : 'Locked time'}
		bind:value={lockedAt}
		bind:zone={lockedZone}
		zones={zones}
		labels={words}
		{entryFormats}
		locale={dutch ? 'nl' : 'en-GB'}
		disabled
	/>
</div>
