<script lang="ts">
	import DateRangePicker from '#blocks/DateRangePicker.svelte';
	import type { DateRangeValue } from '#blocks/DateRangePicker.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let value = $state<DateRangeValue>({ start: '', end: '' });

	const minValue = '2026-01-01';
	const maxValue = '2026-12-31';

	const presets = $derived([
		{
			id: 'last-7-days',
			label: stress ? 'Last 7 days of the reporting period' : 'Last 7 days',
			start: '2026-01-08',
			end: '2026-01-14'
		},
		{
			id: 'last-30-days',
			label: 'Last 30 days',
			start: '2026-01-01',
			end: '2026-01-30'
		},
		{
			id: 'first-quarter',
			label: 'First quarter of 2026',
			start: '2026-01-01',
			end: '2026-03-31'
		}
	]);

	function formatIsoDate(iso: string): string {
		if (iso === '') return '';
		const parts = iso.split('-').map((part) => Number(part));
		const year = parts[0] ?? 2026;
		const month = (parts[1] ?? 1) - 1;
		const day = parts[2] ?? 1;
		return new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeZone: 'UTC' }).format(
			new Date(Date.UTC(year, month, day))
		);
	}

	const rangeText = $derived(
		value.start !== '' && value.end !== ''
			? `${formatIsoDate(value.start)} to ${formatIsoDate(value.end)}`
			: 'No range selected.'
	);
</script>

<div class="max-w-md space-y-4">
	<DateRangePicker
		bind:value
		label={stress ? 'Reporting period for the project summary' : 'Reporting period'}
		{presets}
		{locale}
		{minValue}
		{maxValue}
		clearable
		placeholder={stress ? 'Day, month, year' : undefined}
		startLabel="Period start"
		endLabel="Period end"
		id="demo-date-range"
	/>
	<p class="text-sm text-muted-foreground" aria-live="polite">
		Selected range: <span class="font-medium text-foreground">{rangeText}</span>
	</p>
	<p class="font-mono text-sm text-muted-foreground">
		{value.start || '(no start)'} / {value.end || '(no end)'}
	</p>

	<DateRangePicker
		label="Range with the end before the start"
		value={{ start: '2026-03-20', end: '2026-03-02' }}
		{presets}
		{locale}
		{minValue}
		{maxValue}
		rangeErrorLabel="The end date comes before the start date. Pick an end date on or after the start."
		id="demo-date-range-error"
	/>

	<DateRangePicker
		label="Range the consumer marks invalid"
		value={{ start: '2026-05-01', end: '2026-05-31' }}
		{presets}
		{locale}
		{minValue}
		{maxValue}
		ariaInvalid
		invalidLabel="Confirm the reporting period before you save."
		id="demo-date-range-invalid"
	/>

	<DateRangePicker
		label="Disabled range"
		value={{ start: '2026-02-01', end: '2026-02-28' }}
		{locale}
		{minValue}
		{maxValue}
		disabled
		applyLabel="Save period"
		cancelLabel="Discard"
		presetsLabel="Shortcuts"
		calendarLabel="Open range calendar"
		id="demo-date-range-disabled"
	/>
</div>
