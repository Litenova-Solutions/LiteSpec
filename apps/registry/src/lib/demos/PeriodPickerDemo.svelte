<script lang="ts">
	import PeriodPicker, {
		type PeriodPickerLabels,
		type PeriodPickerValue
	} from '#blocks/PeriodPicker.svelte';
	import { periodOf, type Period } from '#blocks/period-helpers.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	// The expense report period is drawn around this day, so the demo reads the same on every run.
	const anchor = '2026-05-14';
	const dutch = $derived(locale === 'nl');

	const dayFormat = $derived(new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeZone: 'UTC' }));
	const monthFormat = $derived(new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric', timeZone: 'UTC' }));

	function dayText(iso: string): string {
		const [year, month, day] = iso.split('-').map(Number) as [number, number, number];
		return dayFormat.format(new Date(Date.UTC(year, month - 1, day)));
	}

	function rangeText(period: Period): string {
		return dutch ? `${dayText(period.from)} t/m ${dayText(period.to)}` : `${dayText(period.from)} to ${dayText(period.to)}`;
	}

	const labels = $derived<PeriodPickerLabels>({
		legend: dutch
			? 'Periode van de declaratie'
			: stress
				? 'Reporting period for the travel, meals and lodging expense report of the whole trip'
				: 'Expense report period',
		presets: dutch
			? { month: 'Maand', quarter: 'Kwartaal', 'fiscal-year': 'Boekjaar', year: 'Jaar', custom: 'Aangepast' }
			: { month: 'Month', quarter: 'Quarter', 'fiscal-year': 'Fiscal year', year: 'Year', custom: 'Custom' },
		previous: dutch ? 'Een periode terug' : 'Step back one period',
		next: dutch ? 'Een periode vooruit' : 'Step forward one period',
		periodText: (period, preset) => {
			const year = Number(period.from.slice(0, 4));
			const startMonth = Number(period.from.slice(5, 7));
			if (preset === 'month') {
				return monthFormat.format(new Date(Date.UTC(year, startMonth - 1, 1)));
			}
			if (preset === 'quarter') {
				const quarter = Math.floor((startMonth - 1) / 3) + 1;
				return dutch ? `K${quarter} ${year}` : `Q${quarter} ${year}`;
			}
			if (preset === 'fiscal-year') {
				const endYear = String(Number(period.to.slice(0, 4))).slice(2);
				return dutch ? `Boekjaar ${year}/${endYear}` : `Fiscal year ${year}/${endYear}`;
			}
			if (preset === 'year') return String(year);
			return rangeText(period);
		},
		comparison: dutch ? 'Vergelijken met' : 'Compare with',
		comparisons: dutch
			? { none: 'Geen vergelijking', 'previous-period': 'Vorige periode', 'same-period-last-year': 'Zelfde periode vorig jaar' }
			: { none: 'No comparison', 'previous-period': 'Previous period', 'same-period-last-year': 'Same period last year' },
		comparisonText: (period, kind) =>
			dutch
				? `Vergeleken met ${rangeText(period)}, ${kind === 'previous-period' ? 'vorige periode' : 'zelfde periode vorig jaar'}`
				: `Compared with ${rangeText(period)}, ${kind === 'previous-period' ? 'previous period' : 'same period last year'}`,
		custom: dutch
			? {
					label: 'Aangepaste periode',
					startLabel: 'Begin van de periode',
					endLabel: 'Einde van de periode',
					calendarLabel: 'Open agenda van de periode',
					clearLabel: 'Aangepaste periode wissen',
					rangeErrorLabel: 'De einddatum ligt voor de begindatum.',
					invalidLabel: 'Vul een geldige periode in.',
					applyLabel: 'Toepassen',
					cancelLabel: 'Annuleren'
				}
			: {
					label: 'Custom period',
					startLabel: 'Period start',
					endLabel: 'Period end',
					calendarLabel: 'Open period calendar',
					clearLabel: 'Clear custom period',
					rangeErrorLabel: 'The end date comes before the start date.',
					invalidLabel: 'Enter a valid period.',
					applyLabel: 'Apply',
					cancelLabel: 'Cancel'
				}
	});

	// Calendar month, the default: the picker names the month that holds the anchor.
	let month = $state<PeriodPickerValue>({
		period: periodOf('month', anchor),
		preset: 'month',
		comparison: null
	});

	// A fiscal year that starts in April, with the previous period on.
	let fiscal = $state<PeriodPickerValue>({
		period: periodOf('fiscal-year', anchor, { fiscalYearStartMonth: 4 }),
		preset: 'fiscal-year',
		comparison: 'previous-period'
	});

	// A custom range that covers 29 February 2028; the same period last year clamps to 28 February 2027.
	let leapDay = $state<PeriodPickerValue>({
		period: { from: '2028-02-01', to: '2028-02-29' },
		preset: 'custom',
		comparison: 'same-period-last-year'
	});

	// A reduced set: only the month and year presets, and no comparison select.
	let reduced = $state<PeriodPickerValue>({
		period: periodOf('year', anchor),
		preset: 'year',
		comparison: null
	});

	let disabledValue = $state<PeriodPickerValue>({
		period: periodOf('quarter', anchor),
		preset: 'quarter',
		comparison: 'previous-period'
	});
</script>

<div class="max-w-xl space-y-8">
	<PeriodPicker bind:value={month} {anchor} {labels} {locale} />

	<PeriodPicker
		bind:value={fiscal}
		{anchor}
		fiscalYearStartMonth={4}
		{labels}
		{locale}
	/>

	<PeriodPicker bind:value={leapDay} {anchor} {labels} {locale} />

	<PeriodPicker
		bind:value={reduced}
		{anchor}
		presets={['month', 'year']}
		comparisons={[]}
		{labels}
		{locale}
	/>

	<PeriodPicker bind:value={disabledValue} {anchor} {labels} {locale} disabled />
</div>
