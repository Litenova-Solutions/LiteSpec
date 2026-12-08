<script lang="ts">
	import ChartCard from '#blocks/ChartCard.svelte';
	import { formatAmountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const monthLabels = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
	const baseRevenue = [4200, 5100, 4800, 6300, 5900, 7100, 6800, 7400, 8100, 7900, 8600, 9200];
	const baseCosts = [2600, 3100, 2900, 3400, 3300, 3800, 3600, 3950, 4100, 4300, 4500, 4700];

	const data = $derived(
		(stress ? monthLabels : monthLabels.slice(0, 6)).map((label, index) => ({
			label,
			revenue: baseRevenue[index] ?? 0,
			costs: baseCosts[index] ?? 0
		}))
	);
</script>

<ChartCard
	title="Monthly totals"
	description={stress ? 'Revenue and costs per month with a full year of data points for stress testing the chart layout.' : 'Revenue and costs per month.'}
	series={[
		{ key: 'revenue', label: 'Revenue' },
		{ key: 'costs', label: 'Costs' }
	]}
	{data}
	xKey="label"
	xLabel="Month"
	{locale}
	chartType={stress ? 'line' : 'bar'}
	formatValue={(value) => formatAmountText(locale, value)}
/>
