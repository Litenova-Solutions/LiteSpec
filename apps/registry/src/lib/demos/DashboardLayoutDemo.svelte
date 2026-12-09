<script lang="ts">
	import DashboardLayout from '#blocks/DashboardLayout.svelte';
	import ActionBannerStrip from '#blocks/ActionBannerStrip.svelte';
	import BreakdownList from '#blocks/BreakdownList.svelte';
	import ChartCard from '#blocks/ChartCard.svelte';
	import QueueList from '#blocks/QueueList.svelte';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let period = $state('quarter');
	let splitRatio = $state<'weighted' | 'equal'>('weighted');
	let status = $state('');

	const splitOptions: { value: 'weighted' | 'equal'; label: string }[] = [
		{ value: 'weighted', label: 'Weighted split' },
		{ value: 'equal', label: 'Equal split' }
	];

	const periods = [
		{ value: 'month', label: 'This month' },
		{ value: 'quarter', label: 'This quarter' },
		{ value: 'year', label: 'This year' }
	];

	function periodToggleClass(active: boolean): string {
		return [
			'inline-flex h-8 items-center rounded-md border px-2.5 text-xs font-medium',
			active
				? 'border-border bg-secondary text-secondary-foreground'
				: 'border-input bg-background text-muted-foreground hover:text-foreground'
		].join(' ');
	}

	const metricsItems = $derived(
		stress
			? [
					{ id: 'projects', label: 'Active projects across all workspaces', value: formatCountText(locale, 1284), badge: { label: 'On track', tone: 'positive' as const } },
					{ id: 'tasks', label: 'Open tasks waiting for review', value: formatCountText(locale, 342), badge: { label: 'Needs attention', tone: 'caution' as const } },
					{ id: 'revenue', label: 'Revenue this quarter', value: formatAmountText(locale, 184250.5), subtext: 'Compared with last quarter' },
					{ id: 'done', label: 'Completed this month', value: formatCountText(locale, 96), mono: true },
					{ id: 'members', label: 'Workspace members', value: formatCountText(locale, 58) },
					{ id: 'storage', label: 'Storage used', value: '1.9 TB', subtext: 'Of a 2 TB quota', mono: true }
				]
			: [
					{ id: 'projects', label: 'Active projects', value: formatCountText(locale, 24), subtext: 'Across 4 workspaces', badge: { label: 'On track', tone: 'positive' as const } },
					{ id: 'tasks', label: 'Open tasks', value: formatCountText(locale, 42), badge: { label: 'Needs attention', tone: 'caution' as const } },
					{ id: 'revenue', label: 'Revenue this quarter', value: formatAmountText(locale, 48250.5), subtext: 'Compared with last quarter' },
					{ id: 'done', label: 'Completed this month', value: formatCountText(locale, 96), mono: true }
				]
	);

	const attentionItems = $derived(
		stress
			? [
					{ id: 'syncs', label: 'Failed synchronisations that need a retry', countText: formatCountText(locale, 1204), href: '#demo-primary', tone: 'destructive' as const },
					{ id: 'approvals', label: 'Pending approvals', countText: formatCountText(locale, 12), href: '#demo-primary', tone: 'caution' as const },
					{ id: 'mentions', label: 'New mentions', countText: formatCountText(locale, 5), href: '#demo-primary', tone: 'info' as const },
					{ id: 'invites', label: 'Open invitations', countText: formatCountText(locale, 3), href: '#demo-primary', tone: 'neutral' as const }
				]
			: [
					{ id: 'syncs', label: 'Failed syncs', countText: formatCountText(locale, 3), href: '#demo-primary', tone: 'destructive' as const },
					{ id: 'approvals', label: 'Pending approvals', countText: formatCountText(locale, 12), href: '#demo-primary', tone: 'caution' as const },
					{ id: 'mentions', label: 'New mentions', countText: formatCountText(locale, 5), href: '#demo-primary', tone: 'info' as const }
				]
	);

	const revenue = [4200, 5100, 4800, 6300, 5900, 7100, 6800, 7400, 8100, 7900, 8600, 9200];
	const costs = [2600, 3100, 2900, 3400, 3300, 3800, 3600, 3950, 4100, 4300, 4500, 4700];
	const chartData = $derived(
		(stress
			? ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December']
			: ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun']
		).map((label, index) => ({
			label,
			revenue: revenue[index] ?? 0,
			costs: costs[index] ?? 0
		}))
	);
</script>

<DashboardLayout
	title={stress ? 'Workspace overview for the complete reporting period' : 'Workspace overview'}
	description="Metrics, attention items, a chart, spending, and the work queue on one dashboard page."
	{metricsItems}
	metricsDensity="kpi"
	splitRatio={splitRatio}
	{attentionItems}
	attentionAction={{
		label: 'View all',
		onSelect: () => (status = 'All attention groups are listed above.')
	}}
	attentionLabel="Items needing attention"
>
	{#snippet controls()}
		<div class="flex flex-wrap items-center gap-2" role="group" aria-label="Reporting period">
			{#each periods as option (option.value)}
				<button
					type="button"
					aria-pressed={period === option.value}
					class={periodToggleClass(period === option.value)}
					onclick={() => {
						period = option.value;
						status = `Showing ${option.label.toLowerCase()} figures in this demo.`;
					}}
				>
					{option.label}
				</button>
			{/each}
		</div>
		<div class="flex flex-wrap items-center gap-2" role="group" aria-label="Primary and secondary split">
			{#each splitOptions as option (option.value)}
				<button
					type="button"
					aria-pressed={splitRatio === option.value}
					class={periodToggleClass(splitRatio === option.value)}
					onclick={() => {
						splitRatio = option.value;
						status = `Showing the ${option.label.toLowerCase()} for the chart and breakdown.`;
					}}
				>
					{option.label}
				</button>
			{/each}
		</div>
		{#if status !== ''}
			<p class="text-sm text-muted-foreground" aria-live="polite">{status}</p>
		{/if}
	{/snippet}

	{#snippet banner()}
		<ActionBannerStrip
			variant="inline-alert"
			tone="caution"
			title="Quarterly report needs review"
			description="Three tasks are blocked and twelve items wait for review."
			pills={[
				{
					id: 'reviews',
					label: 'Pending reviews',
					count: 12,
					tone: 'caution',
					onSelect: () => (status = 'Opened the pending reviews from the banner.')
				}
			]}
		/>
	{/snippet}

	{#snippet primary()}
		<div id="demo-primary">
			<ChartCard
				title="Monthly totals"
				description="Revenue and costs per month."
				series={[
					{ key: 'revenue', label: 'Revenue' },
					{ key: 'costs', label: 'Costs' }
				]}
				data={chartData}
				xKey="label"
				xLabel="Month"
				{locale}
				chartType="bar"
				formatValue={(value) => formatAmountText(locale, value)}
			/>
		</div>
	{/snippet}

	{#snippet secondary()}
		<BreakdownList
			title="Spending by category"
			subtitle="This quarter"
			variant="bars"
			headingLevel={3}
			items={[
				{ id: 'travel', label: 'Travel', amountText: formatAmountText(locale, 1240.5), sharePercent: 38 },
				{ id: 'software', label: 'Software', amountText: formatAmountText(locale, 980), sharePercent: 30 },
				{ id: 'services', label: 'Services', amountText: formatAmountText(locale, 640), sharePercent: 20 },
				{ id: 'supplies', label: 'Supplies', amountText: formatAmountText(locale, 400), sharePercent: 12 }
			]}
		/>
	{/snippet}

	{#snippet queues()}
		<QueueList
			title="Work queue"
			headingLevel={3}
			layout="tabbed"
			sections={[
				{
					id: 'review',
					label: 'Needs review',
					countText: formatCountText(locale, 3),
					items: [
						{
							id: 'q1',
							kindLabel: 'Report',
							title: 'Quarterly report',
							subtitle: 'Finance',
							amountText: formatAmountText(locale, 1240.5),
							status: { label: 'Pending', tone: 'caution' },
							actions: [{ label: 'Open', onSelect: () => (status = 'Opened Quarterly report from the queue.') }]
						},
						{
							id: 'q2',
							kindLabel: 'Request',
							title: 'Budget request',
							subtitle: 'Operations',
							amountText: formatAmountText(locale, 860),
							status: { label: 'Pending', tone: 'caution' },
							actions: [{ label: 'Open', onSelect: () => (status = 'Opened Budget request from the queue.') }]
						},
						{
							id: 'q3',
							kindLabel: 'Document',
							title: 'Contract draft',
							subtitle: 'Legal',
							status: { label: 'Waiting', tone: 'info' },
							actions: [{ label: 'Open', onSelect: () => (status = 'Opened Contract draft from the queue.') }]
						}
					]
				}
			]}
		/>
	{/snippet}
</DashboardLayout>
