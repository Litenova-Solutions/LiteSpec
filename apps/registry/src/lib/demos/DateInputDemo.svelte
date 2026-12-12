<script lang="ts">
	import DateInput from '#blocks/DateInput.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let startValue = $state('');
	let dueValue = $state('2026-03-15');
	let readonlyValue = $state('2026-07-04');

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
	<DateInput
		label={stress ? 'Project start date for the reporting period' : 'Start date'}
		bind:value={startValue}
		{locale}
		{minValue}
		{maxValue}
		defaultMonthIso="2026-01-01"
		clearable
		placeholder={stress ? 'Day, month, year' : undefined}
		id="demo-date-start"
	/>
	<p class="text-sm text-muted-foreground" aria-live="polite">
		Start ISO date: <span class="font-mono text-foreground">{startValue || '(none)'}</span>
	</p>

	<DateInput
		label="Due date"
		bind:value={dueValue}
		{locale}
		{minValue}
		{maxValue}
		clearable
		id="demo-date-due"
	/>
	<p class="text-sm text-muted-foreground" aria-live="polite">
		Due date: <span class="font-medium text-foreground">{formatIsoDate(dueValue)}</span>
	</p>

	<DateInput
		label="Outside the allowed dates"
		value="2025-06-01"
		{locale}
		{minValue}
		{maxValue}
		id="demo-date-outside"
	/>

	<DateInput
		label="Entry only, no calendar"
		value="2026-05-20"
		{locale}
		{minValue}
		{maxValue}
		showCalendarTrigger={false}
		showHint={false}
		id="demo-date-typed"
	/>

	<DateInput
		label="Read only"
		bind:value={readonlyValue}
		{locale}
		readonly
		id="demo-date-readonly"
	/>

	<DateInput
		label="Disabled"
		value="2026-09-01"
		{locale}
		disabled
		id="demo-date-disabled"
	/>

	<DateInput
		label="Fixed to the UK order"
		value="2026-02-14"
		locale="en-GB"
		{minValue}
		{maxValue}
		id="demo-date-uk"
	/>

	<DateInput
		label="Caller-supplied error text"
		value=""
		{locale}
		ariaInvalid
		invalidLabel="Enter a due date on or before the contract end."
		id="demo-date-custom-error"
	/>

	<DateInput
		label="Named for a form field"
		value="2026-10-10"
		{locale}
		name="renewal_date"
		{minValue}
		{maxValue}
		id="demo-date-named"
	/>
</div>
