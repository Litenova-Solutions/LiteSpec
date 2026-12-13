<script lang="ts">
	import TimeInput, { type TimeInputLabels } from '#blocks/TimeInput.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const dutch = $derived(locale === 'nl');
	const words = $derived<TimeInputLabels>(
		dutch
			? {
					invalid: 'Vul een geldige tijd in, zoals 09:30.',
					increase: 'Tijd vijftien minuten later',
					decrease: 'Tijd vijftien minuten eerder',
					am: 'a.m.',
					pm: 'p.m.'
				}
			: {
					invalid: 'Enter a valid time, such as 09:30.',
					increase: 'Later by fifteen minutes',
					decrease: 'Earlier by fifteen minutes',
					am: 'am',
					pm: 'pm'
				}
	);

	let opening = $state('09:00');
	let sendAt = $state('09:30');
	let start = $state('14:30');
	let optional = $state('');
	let locked = $state('08:15');
</script>

<div class="max-w-sm space-y-5">
	<TimeInput
		id="demo-time-opening"
		label={stress ? 'Opening time of the counter on the ground floor of the main office' : dutch ? 'Openingstijd' : 'Opening time'}
		bind:value={opening}
		labels={words}
	/>

	<TimeInput
		id="demo-time-send"
		label={dutch ? 'Verzendtijd, met stappen van een kwartier' : 'Send time, in steps of a quarter hour'}
		bind:value={sendAt}
		labels={words}
		minuteStep={15}
		description={dutch ? 'Tik op de pijltjes om een kwartier te verschuiven.' : 'Use the arrows to move by a quarter hour.'}
	/>

	<TimeInput
		id="demo-time-start"
		label={dutch ? 'Begin, in twaalf uur' : 'Start, on a 12-hour clock'}
		bind:value={start}
		labels={words}
		hour12
	/>

	<TimeInput
		id="demo-time-optional"
		label={dutch ? 'Optionele tijd' : 'Optional time'}
		bind:value={optional}
		labels={words}
	/>

	<TimeInput
		id="demo-time-error"
		label={dutch ? 'Sluitingstijd' : 'Closing time'}
		value="18:00"
		labels={words}
		error={dutch ? 'De sluitingstijd ligt na de openingstijd.' : 'The closing time is after the opening time.'}
	/>

	<TimeInput
		id="demo-time-locked"
		label={dutch ? 'Vergrendelde tijd' : 'Locked time'}
		bind:value={locked}
		labels={words}
		disabled
	/>
</div>
