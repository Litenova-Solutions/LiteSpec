<script lang="ts">
	import MetricStrip from '#blocks/MetricStrip.svelte';
	import type { MetricStripItem } from '#blocks/MetricStrip.svelte';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const items: MetricStripItem[] = $derived(
		stress
			? [
					{
						id: 'projects',
						label: 'Active projects across all workspaces',
						value: formatCountText(locale, 1284),
						subtext: 'Across 12 workspaces',
						badge: { label: 'On track', tone: 'positive' },
						helpTitle: 'Active projects',
						helpBody: 'Projects with at least one open task.'
					},
					{
						id: 'tasks',
						label: 'Open tasks that are waiting for review',
						value: formatCountText(locale, 342),
						badge: { label: 'Needs attention', tone: 'caution' },
						helpTitle: 'Open tasks',
						helpBody: 'Tasks assigned but not yet started or finished.'
					},
					{
						id: 'revenue',
						label: 'Revenue this quarter',
						value: formatAmountText(locale, 184250.5),
						subtext: 'Compared with last quarter'
					},
					{ id: 'done', label: 'Completed this month', value: formatCountText(locale, 96), mono: true },
					{ id: 'members', label: 'Workspace members', value: formatCountText(locale, 58) },
					{
						id: 'storage',
						label: 'Storage used',
						value: '1.9 TB',
						subtext: 'Of a 2 TB quota',
						mono: true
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
						id: 'revenue',
						label: 'Revenue this quarter',
						value: formatAmountText(locale, 48250.5),
						subtext: 'Compared with last quarter'
					},
					{ id: 'done', label: 'Completed this month', value: formatCountText(locale, 96), mono: true },
					{
						id: 'storage',
						label: 'Storage used',
						value: '128 GB',
						subtext: 'Of a 200 GB quota',
						mono: true
					}
				]
	);
</script>

<div class="space-y-4">
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">KPI density</p>
		<MetricStrip {items} density="kpi" />
	</div>
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Meta density</p>
		<MetricStrip items={items.slice(0, 3)} density="meta" />
	</div>
</div>
