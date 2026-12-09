<script lang="ts">
	import DateInput from '#blocks/DateInput.svelte';
	import { Label } from '#lib/components/ui/label/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let startValue = $state('');
	let dueValue = $state('2026-03-15');
	let startInvalid = $state(false);

	const minValue = '2026-01-01';
	const maxValue = '2026-12-31';

	function formatIsoDate(iso: string): string {
		if (iso === '') return '(none)';
		const parts = iso.split('-').map((part) => Number(part));
		const year = parts[0] ?? 2026;
		const month = (parts[1] ?? 1) - 1;
		const day = parts[2] ?? 1;
		return new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeZone: 'UTC' }).format(
			new Date(Date.UTC(year, month, day))
		);
	}
</script>

<div class="max-w-sm space-y-5">
	<div class="space-y-2">
		<Label for="demo-date-start">
			{stress ? 'Project start date for the reporting period' : 'Start date'}
		</Label>
		<DateInput
			id="demo-date-start"
			bind:value={startValue}
			{locale}
			{minValue}
			{maxValue}
			clearable
			placeholder={stress ? 'Day, month, year' : undefined}
			onInvalidChange={(invalid) => (startInvalid = invalid)}
		/>
		<p class="text-sm text-muted-foreground">
			Bounded between {formatIsoDate(minValue)} and {formatIsoDate(maxValue)}. Type a date in this
			locale order, or use the calendar button.
		</p>
		{#if startInvalid}
			<p class="text-sm text-destructive" role="alert">
				That date is not valid. Enter a real day, month, and year within the bounds.
			</p>
		{/if}
		<p class="text-sm text-muted-foreground" aria-live="polite">
			Start ISO date: <span class="font-mono text-foreground">{startValue || '(none)'}</span>
		</p>
	</div>

	<div class="space-y-2">
		<Label for="demo-date-due">Due date</Label>
		<DateInput id="demo-date-due" bind:value={dueValue} {locale} {minValue} {maxValue} clearable />
		<p class="text-sm text-muted-foreground" aria-live="polite">
			Due date: <span class="font-medium text-foreground">{formatIsoDate(dueValue)}</span>
			<span class="font-mono"> ({dueValue || '(none)'})</span>
		</p>
	</div>
</div>
