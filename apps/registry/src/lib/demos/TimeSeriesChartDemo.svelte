<script lang="ts">
	import TimeSeriesChart, { type TimeSeriesChartLabels } from '#blocks/TimeSeriesChart.svelte';
	import type { TimePoint, TickSpan } from '#blocks/chart-recipe-helpers.js';
	import { formatAmountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const nl = $derived(locale === 'nl');

	const labels = $derived<TimeSeriesChartLabels>(
		nl
			? {
					chartView: 'Grafiek',
					tableView: 'Tabel',
					viewGroup: 'Grafiek of tabel',
					dateHeader: 'Datum',
					noValue: '-',
					loading: 'Terugbetaalde totalen laden',
					empty: 'Nog geen terugbetaalde totalen',
					errorTitle: 'Terugbetaalde totalen laden mislukt',
					retry: 'Opnieuw proberen'
				}
			: {
					chartView: 'Chart',
					tableView: 'Table',
					viewGroup: 'Chart or table',
					dateHeader: 'Date',
					noValue: '-',
					loading: 'Loading reimbursed totals',
					empty: 'No reimbursed totals yet',
					errorTitle: 'Reimbursed totals did not load',
					retry: 'Try again'
				}
	);

	// The span of the data picks the tick unit; the label names that unit for the reader.
	function formatTick(date: string, span: TickSpan): string {
		const options: Intl.DateTimeFormatOptions =
			span === 'years'
				? { year: 'numeric', timeZone: 'UTC' }
				: span === 'months'
					? { month: 'short', year: '2-digit', timeZone: 'UTC' }
					: { day: 'numeric', month: 'short', timeZone: 'UTC' };
		return new Intl.DateTimeFormat(locale, options).format(new Date(`${date}T00:00:00Z`));
	}

	let retried = $state('');

	const amount = (value: number) => formatAmountText(locale, value);

	// Twelve months of 2026 with June as a month with no figures.
	const monthly: TimePoint[] = [
		{ date: '2026-01-01', values: { reimbursed: 1820.4, submitted: 2100, approved: 1930 } },
		{ date: '2026-02-01', values: { reimbursed: 2210, submitted: 2480, approved: 2290 } },
		{ date: '2026-03-01', values: { reimbursed: 1975.15, submitted: 2230, approved: 2050 } },
		{ date: '2026-04-01', values: { reimbursed: 2430.8, submitted: 2660, approved: 2510 } },
		{ date: '2026-05-01', values: { reimbursed: 2295.6, submitted: 2540, approved: 2380 } },
		{ date: '2026-06-01', values: null },
		{ date: '2026-07-01', values: { reimbursed: 2650.25, submitted: 2900, approved: 2720 } },
		{ date: '2026-08-01', values: { reimbursed: 2410, submitted: 2650, approved: 2470 } },
		{ date: '2026-09-01', values: { reimbursed: 2875.1, submitted: 3100, approved: 2960 } },
		{ date: '2026-10-01', values: { reimbursed: 3010.45, submitted: 3290, approved: 3105 } },
		{ date: '2026-11-01', values: { reimbursed: 2790, submitted: 3040, approved: 2860 } },
		{ date: '2026-12-01', values: { reimbursed: 3205.75, submitted: 3460, approved: 3300 } }
	];

	// Four hundred days of one series with a gap every forty-fifth day, for the stress case.
	const daily: TimePoint[] = Array.from({ length: 400 }, (_, index) => {
		const time = Date.UTC(2025, 0, 1) + index * 86_400_000;
		const date = new Date(time).toISOString().slice(0, 10);
		return {
			date,
			values: index % 45 === 44 ? null : { reimbursed: 100 + ((index * 37) % 90) * 3.5 }
		};
	});

	const oneSeries = $derived([{ key: 'reimbursed', label: nl ? 'Terugbetaald' : 'Reimbursed' }]);
	const threeSeries = $derived([
		{ key: 'submitted', label: nl ? 'Ingediend' : 'Submitted' },
		{ key: 'approved', label: nl ? 'Goedgekeurd' : 'Approved' },
		{ key: 'reimbursed', label: nl ? 'Terugbetaald' : 'Reimbursed' }
	]);
</script>

<div class="space-y-6">
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">
			{nl ? 'Een lijn met een maand zonder cijfers als gat' : 'One line with a month with no figures as a gap'}
		</p>
		<TimeSeriesChart
			title={nl ? 'Terugbetaalde totalen per maand' : 'Reimbursed totals per month'}
			description={nl
				? 'Juni heeft geen cijfers, en de lijn breekt daar.'
				: 'June has no figures, and the line breaks there.'}
			series={oneSeries}
			points={monthly}
			gapPolicy="break"
			{formatTick}
			formatValue={amount}
			{locale}
			referenceLine={{ value: 2500, label: 'Budget' }}
			{labels}
		/>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">
			{nl ? 'Drie reeksen als vlak, met de lijn over het gat heen' : 'Three series as areas, with the line run across the gap'}
		</p>
		<TimeSeriesChart
			title={nl ? 'Ingediend, goedgekeurd en terugbetaald' : 'Submitted, approved and reimbursed'}
			series={threeSeries}
			points={monthly}
			kind="area"
			gapPolicy="connect"
			{formatTick}
			formatValue={amount}
			{locale}
			{labels}
		/>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">
			{nl ? 'Dagelijkse reeks van vierhonderd dagen' : 'Daily series of four hundred days'}
		</p>
		<TimeSeriesChart
			title={stress
				? nl
					? 'Dagelijkse terugbetalingen over vierhonderd dagen met lange titel om de kaart te testen'
					: 'Daily reimbursements over four hundred days with a long title to stress the card'
				: nl
					? 'Dagelijkse terugbetalingen'
					: 'Daily reimbursements'}
			series={oneSeries}
			points={stress ? daily : daily.slice(0, 31)}
			gapPolicy="break"
			{formatTick}
			formatValue={amount}
			{locale}
			{labels}
		/>
	</div>

	<div class="grid gap-4 @container">
		<div class="grid gap-4 @lg:grid-cols-3">
			<TimeSeriesChart
				title={nl ? 'Laden' : 'Loading example'}
				series={oneSeries}
				points={[]}
				{formatTick}
				{locale}
				{labels}
				loading
			/>
			<TimeSeriesChart
				title={nl ? 'Leeg' : 'Empty example'}
				series={oneSeries}
				points={[]}
				{formatTick}
				{locale}
				{labels}
			/>
			<TimeSeriesChart
				title={nl ? 'Fout' : 'Error example'}
				series={oneSeries}
				points={monthly}
				{formatTick}
				{locale}
				{labels}
				error={nl ? 'De totalen zijn nu niet beschikbaar.' : 'The totals are unavailable right now.'}
				onRetry={() => (retried = nl ? 'Totalen opnieuw geladen.' : 'Retried loading the totals.')}
			/>
		</div>
		{#if retried !== ''}
			<p class="text-sm" aria-live="polite">{retried}</p>
		{/if}
	</div>
</div>
