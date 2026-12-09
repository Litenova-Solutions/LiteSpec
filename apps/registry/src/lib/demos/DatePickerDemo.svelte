<script lang="ts">
	import DatePicker from '#blocks/DatePicker.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let value = $state('');

	const minValue = '2026-01-01';
	const maxValue = '2026-12-31';

	function formatIsoDate(iso: string): string {
		const parts = iso.split('-').map((part) => Number(part));
		const year = parts[0] ?? 2026;
		const month = (parts[1] ?? 1) - 1;
		const day = parts[2] ?? 1;
		return new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeZone: 'UTC' }).format(
			new Date(Date.UTC(year, month, day))
		);
	}

	const boundsText = $derived(
		`Earliest date ${formatIsoDate(minValue)}. Latest date ${formatIsoDate(maxValue)}.`
	);
</script>

<div class="max-w-xs space-y-2">
	<span class="text-sm font-medium">Start date</span>
	<DatePicker
		bind:value
		{locale}
		placeholder={stress ? 'Pick a start date for the project reporting period' : 'Pick a date'}
		clearable
		{minValue}
		{maxValue}
		defaultMonthIso="2026-01-01"
	/>
	<p class="text-sm text-muted-foreground">{boundsText}</p>
	<p class="text-sm text-muted-foreground">
		Selected ISO date: <span class="font-mono text-foreground">{value || '(none)'}</span>
	</p>
	{#if value !== ''}
		<p class="text-sm text-muted-foreground">
			Formatted date: <span class="text-foreground">{formatIsoDate(value)}</span>
		</p>
	{/if}
</div>
