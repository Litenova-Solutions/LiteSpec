<script lang="ts">
	import ChartCard from '#blocks/ChartCard.svelte';
	import { formatAmountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	// Stress only adds data: twelve months with full month names and a
	// longer description. The chart type is chosen here, not by stress, so
	// the toggle below is the only thing that changes the chart form.
	const shortLabels = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun'];
	const fullLabels = [
		'January',
		'February',
		'March',
		'April',
		'May',
		'June',
		'July',
		'August',
		'September',
		'October',
		'November',
		'December'
	];
	const baseRevenue = [4200, 5100, 4800, 6300, 5900, 7100, 6800, 7400, 8100, 7900, 8600, 9200];
	const baseCosts = [2600, 3100, 2900, 3400, 3300, 3800, 3600, 3950, 4100, 4300, 4500, 4700];

	const data = $derived(
		(stress ? fullLabels : shortLabels).map((label, index) => ({
			label,
			revenue: baseRevenue[index] ?? 0,
			costs: baseCosts[index] ?? 0
		}))
	);

	let chartType = $state<'bar' | 'line'>('bar');

	function toggleClass(active: boolean): string {
		return [
			'inline-flex h-8 items-center rounded-md border px-2.5 text-xs font-medium',
			active
				? 'border-border bg-secondary text-secondary-foreground'
				: 'border-input bg-background text-muted-foreground hover:text-foreground'
		].join(' ');
	}
</script>

<div class="space-y-3">
	<div class="flex items-center gap-2" role="group" aria-label="Chart type">
		<button
			type="button"
			aria-pressed={chartType === 'bar'}
			class={toggleClass(chartType === 'bar')}
			onclick={() => (chartType = 'bar')}
		>
			Bar chart
		</button>
		<button
			type="button"
			aria-pressed={chartType === 'line'}
			class={toggleClass(chartType === 'line')}
			onclick={() => (chartType = 'line')}
		>
			Line chart
		</button>
	</div>

	<ChartCard
		title="Monthly totals"
		description={stress
			? 'Revenue and costs per month with a full year of data points for stress testing the chart layout.'
			: 'Revenue and costs per month.'}
		series={[
			{ key: 'revenue', label: 'Revenue' },
			{ key: 'costs', label: 'Costs' }
		]}
		{data}
		xKey="label"
		xLabel="Month"
		{locale}
		{chartType}
		formatValue={(value) => formatAmountText(locale, value)}
	/>
</div>
