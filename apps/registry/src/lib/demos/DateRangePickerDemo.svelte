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

<div class="max-w-md space-y-2">
	<span class="text-sm font-medium">Reporting period</span>
	<DateRangePicker
		bind:value
		{presets}
		{locale}
		{minValue}
		{maxValue}
		clearable
		placeholder={stress ? 'Select a reporting period start and end date' : 'Select date range'}
	/>
	<p class="text-sm text-muted-foreground">
		Bounds: {formatIsoDate(minValue)} to {formatIsoDate(maxValue)}.
	</p>
	<p class="text-sm text-muted-foreground" aria-live="polite">
		Selected range: <span class="font-medium text-foreground">{rangeText}</span>
	</p>
	<p class="font-mono text-sm text-muted-foreground">
		{value.start || '(no start)'} / {value.end || '(no end)'}
	</p>
</div>
