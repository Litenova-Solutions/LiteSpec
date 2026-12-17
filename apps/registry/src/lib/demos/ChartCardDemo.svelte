<script lang="ts">
	import ChartCard from '#blocks/ChartCard.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatAmountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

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

	const allData = $derived(
		(stress ? fullLabels : shortLabels).map((label, index) => ({
			label,
			revenue: baseRevenue[index] ?? 0,
			costs: baseCosts[index] ?? 0
		}))
	);

	let chartType = $state<'bar' | 'line'>('bar');
	let labelChartType = $state<'bar' | 'line'>('line');
	let range = $state<'3m' | '6m'>('6m');
	let retryStatus = $state('');

	const data = $derived(range === '3m' ? allData.slice(-3) : allData.slice(-6));
</script>

<div class="space-y-4">
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Chart with period controls and chart type toggle</p>
		<ChartCard
			title="Monthly totals"
			description={stress
				? 'Revenue and costs per month with a full year of data points for stress testing the chart layout and header controls.'
				: 'Revenue and costs per month.'}
			series={[
				{ key: 'revenue', label: 'Revenue' },
				{ key: 'costs', label: 'Costs' }
			]}
			{data}
			xKey="label"
			xLabel="Month"
			{locale}
			bind:chartType
			allowChartTypeToggle
			formatValue={(value) => formatAmountText(locale, value)}
		>
			{#snippet controls()}
				<div class="flex items-center gap-1.5" role="group" aria-label="Period">
					<Button
						size="sm"
						class="min-h-8"
						variant={range === '3m' ? 'secondary' : 'ghost'}
						aria-pressed={range === '3m'}
						onclick={() => (range = '3m')}
					>
						3 months
					</Button>
					<Button
						size="sm"
						class="min-h-8"
						variant={range === '6m' ? 'secondary' : 'ghost'}
						aria-pressed={range === '6m'}
						onclick={() => (range = '6m')}
					>
						6 months
					</Button>
				</div>
			{/snippet}
		</ChartCard>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Labels, a series color and the line chart</p>
		<ChartCard
			title="Costs against revenue"
			description="Costs drawn in a fixed series color."
			series={[
				{ key: 'revenue', label: 'Revenue' },
				{ key: 'costs', label: 'Costs', colorVar: 'var(--chart-2)' }
			]}
			data={allData.slice(-4)}
			xKey="label"
			xLabel="Month"
			{locale}
			bind:chartType={labelChartType}
			allowChartTypeToggle
			barLabel="Columns"
			lineLabel="Lines"
			chartTypeGroupLabel="Drawing style"
			viewGroupLabel="Chart or figures"
			chartViewLabel="Chart"
			tableViewLabel="Figures"
			formatValue={(value) => formatAmountText(locale, value)}
		/>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Loading, empty, and error states</p>
		<div class="@container">
			<div class="grid gap-4 @lg:grid-cols-3">
				<ChartCard
					title="Loading example"
					series={[
						{ key: 'revenue', label: 'Revenue' },
						{ key: 'costs', label: 'Costs' }
					]}
					data={[]}
					xKey="label"
					loading
					loadingLabel="Loading monthly totals"
				/>
				<ChartCard
					title="Empty example"
					series={[
						{ key: 'revenue', label: 'Revenue' },
						{ key: 'costs', label: 'Costs' }
					]}
					data={[]}
					xKey="label"
					emptyText="No monthly totals yet"
				/>
				<ChartCard
					title="Error example"
					series={[
						{ key: 'revenue', label: 'Revenue' },
						{ key: 'costs', label: 'Costs' }
					]}
					data={data}
					xKey="label"
					xLabel="Month"
					{locale}
					error="Monthly totals are unavailable right now."
					errorTitle="Monthly totals did not load"
					retryLabel="Try again"
					onRetry={() => (retryStatus = 'Retried loading monthly totals.')}
				/>
			</div>
		</div>
		{#if retryStatus !== ''}
			<p class="text-sm text-muted-foreground" aria-live="polite">{retryStatus}</p>
		{/if}
	</div>
</div>
