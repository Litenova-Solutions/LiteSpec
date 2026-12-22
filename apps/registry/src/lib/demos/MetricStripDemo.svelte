<script lang="ts">
	import MetricStrip from '#blocks/MetricStrip.svelte';
	import type { MetricStripItem } from '#blocks/MetricStrip.svelte';
	import Sparkline, { type SparklineLabels } from '#blocks/Sparkline.svelte';
	import type { TrendWord } from '#blocks/chart-recipe-helpers.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const nl = $derived(locale === 'nl');
	const trendWords: Record<TrendWord, string> = $derived(
		nl ? { up: 'stijgend', down: 'dalend', flat: 'vlak' } : { up: 'rising', down: 'falling', flat: 'flat' }
	);

	const sparkLabels = $derived<SparklineLabels>(
		nl
			? {
					summary: (first: string, last: string, trend: TrendWord) =>
						`Eerste ${first}, laatste ${last}, ${trendWords[trend]}`,
					loading: 'Trend laden',
					empty: 'Geen gegevens'
				}
			: {
					summary: (first: string, last: string, trend: TrendWord) =>
						`First ${first}, last ${last}, ${trendWords[trend]}`,
					loading: 'Loading the trend',
					empty: 'No data'
				}
	);

	// The trend of each metric that carries a figure, oldest value first.
	const trends = $derived<Record<string, number[]>>(
		stress
			? { projects: [1102, 1148, 1190, 1231, 1262, 1284] }
			: { projects: [18, 19, 21, 20, 22, 24] }
	);

	const items: MetricStripItem[] = $derived(
		stress
			? [
					{
						id: 'projects',
						label: 'Active projects across all workspaces and teams',
						value: formatCountText(locale, 1284),
						comparison: { figure: '+12%', label: 'across 12 workspaces', trend: 'up', tone: 'positive' },
						badge: { label: 'On track', tone: 'positive' },
						helpTitle: 'Active projects',
						helpBody: 'Projects with at least one open task in any workspace.'
					},
					{
						id: 'tasks',
						label: 'Open tasks that are waiting for review by a workspace owner',
						value: formatCountText(locale, 342),
						badge: { label: 'Needs attention', tone: 'caution' },
						helpTitle: 'Open tasks',
						helpBody: 'Tasks assigned but not yet started or finished.'
					},
					{
						id: 'status',
						label: 'Quarter status for the finance workspace',
						badge: { label: 'Reconciliation in progress', tone: 'info' },
						subtext: 'Reviewed this week by the workspace owner and finance lead'
					},
					{
						id: 'revenue',
						label: 'Revenue this quarter from all active projects',
						value: formatAmountText(locale, 1234567.89),
						comparison: { figure: '-2.4%', label: 'vs last quarter, excluding refunds', trend: 'down', tone: 'destructive' },
						href: '#metric-revenue'
					},
					{
						id: 'flat',
						label: 'Completed reviews unchanged from last month',
						value: formatCountText(locale, 96),
						comparison: { figure: '0', label: 'vs last month', trend: 'flat' }
					},
					{
						id: 'storage',
						label: 'Storage used across every workspace',
						value: '1.9 TB',
						subtext: 'Of a 2 TB quota shared across all workspaces'
					}
				]
			: [
					{
						id: 'projects',
						label: 'Active projects',
						value: formatCountText(locale, 24),
						subtext: 'Across 4 workspaces',
						badge: { label: 'On track', tone: 'positive' },
						helpTitle: 'Active projects',
						helpBody: 'Projects with at least one open task.'
					},
					{
						id: 'tasks',
						label: 'Open tasks',
						value: formatCountText(locale, 42),
						badge: { label: 'Needs attention', tone: 'caution' },
						helpTitle: 'Open tasks',
						helpBody: 'Tasks assigned but not yet started or finished.'
					},
					{
						id: 'status',
						label: 'Quarter status',
						badge: { label: 'On track', tone: 'positive' },
						subtext: 'Reviewed this week'
					},
					{
						id: 'revenue',
						label: 'Revenue this quarter',
						value: formatAmountText(locale, 48250.5),
						comparison: { figure: '+6.4%', label: 'vs last quarter', trend: 'up', tone: 'positive' },
						href: '#metric-revenue'
					},
					{
						id: 'done',
						label: 'Completed this month',
						value: formatCountText(locale, 96)
					},
					{
						id: 'storage',
						label: 'Storage used',
						value: '128 GB',
						subtext: 'Of a 200 GB quota'
					}
				]
	);

	const badgeOnlyItems: MetricStripItem[] = $derived(
		stress
			? [
					{
						id: 'deadline',
						label: 'Expense report deadline for the finance workspace',
						badge: { label: 'Due before quarter close', tone: 'caution' },
						subtext: 'Two expense reports are still waiting for manager approval'
					},
					{
						id: 'sync',
						label: 'Bank sync status',
						badge: { label: 'Sync completed with warnings', tone: 'info' }
					},
					{
						id: 'count',
						label: 'Approved expenses this month',
						value: formatAmountText(locale, 18920.75),
						badge: { label: 'Within policy', tone: 'positive' },
						subtext: 'Across 3 departments'
					}
				]
			: [
					{
						id: 'deadline',
						label: 'Expense report deadline',
						badge: { label: 'Due Friday', tone: 'caution' },
						subtext: '2 reports wait for approval'
					},
					{
						id: 'sync',
						label: 'Bank sync status',
						badge: { label: 'All synced', tone: 'positive' }
					},
					{
						id: 'count',
						label: 'Approved expenses this month',
						value: formatAmountText(locale, 18920.75),
						badge: { label: 'Within policy', tone: 'positive' },
						subtext: 'Across 3 departments'
					}
				]
	);
</script>

{#snippet figure(item: MetricStripItem)}
	{#if trends[item.id] !== undefined}
		<Sparkline values={trends[item.id] ?? []} formatValue={(value) => formatCountText(locale, value)} labels={sparkLabels} />
	{/if}
{/snippet}

<div class="space-y-4">
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Figures with comparisons, help and links, and a trend beside the first value</p>
		<MetricStrip {items} {figure} />
	</div>
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Badge as the value</p>
		<MetricStrip items={badgeOnlyItems} />
	</div>
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Narrow container: the grid reflows by minimum width</p>
		<div class="max-w-xs">
			<MetricStrip items={items.slice(0, 3)} explainLabel={(label) => `About ${label}`} {figure} />
		</div>
	</div>
</div>
