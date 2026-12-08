<script lang="ts">
	import DatePicker from '#blocks/DatePicker.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let value = $state('2026-01-15');
</script>

<div class="max-w-xs space-y-2">
	<DatePicker
		bind:value
		{locale}
		placeholder={stress ? 'Pick a start date for the project reporting period' : 'Pick a date'}
		clearable
		minValue="2026-01-01"
		maxValue="2026-12-31"
		defaultMonthIso="2026-06-01"
	/>
	<p class="text-sm text-muted-foreground">Selected ISO date: <span class="font-mono text-foreground">{value || '(none)'}</span></p>
</div>
