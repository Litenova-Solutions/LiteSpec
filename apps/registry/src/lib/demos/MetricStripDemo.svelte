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
						label: 'Active projects across all workspaces and teams',
						value: formatCountText(locale, 1284),
						subtext: 'Across 12 workspaces, up from 9 workspaces last quarter',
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
						subtext: 'Compared with last quarter, excluding refunds and credits',
						href: '#metric-revenue'
					},
					{
						id: 'done',
						label: 'Completed this month',
						value: formatCountText(locale, 96),
						mono: true
					},
					{
						id: 'storage',
						label: 'Storage used across every workspace',
						value: '1.9 TB',
						subtext: 'Of a 2 TB quota shared across all workspaces',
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
						id: 'status',
						label: 'Quarter status',
						badge: { label: 'On track', tone: 'positive' },
						subtext: 'Reviewed this week'
					},
					{
						id: 'revenue',
						label: 'Revenue this quarter',
						value: formatAmountText(locale, 48250.5),
						subtext: 'Compared with last quarter',
						href: '#metric-revenue'
					},
					{
						id: 'done',
						label: 'Completed this month',
						value: formatCountText(locale, 96),
						mono: true
					},
					{
						id: 'storage',
						label: 'Storage used',
						value: '128 GB',
						subtext: 'Of a 200 GB quota',
						mono: true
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

	const cardItems: MetricStripItem[] = $derived(
		stress
			? [
					{
						id: 'approved',
						label: 'Approved expenses this month across every department',
						value: formatAmountText(locale, 18920.75),
						subtext: 'Across 3 departments, excluding amounts still in transit',
						badge: { label: 'Within policy', tone: 'positive' },
						helpTitle: 'Approved expenses',
						helpBody: 'Claimwick expense reports a manager has approved this month.'
					},
					{
						id: 'pending',
						label: 'Expense reports waiting for a manager approval decision',
						value: formatCountText(locale, 8),
						subtext: 'The oldest one has been waiting since Monday',
						badge: { label: 'Needs review', tone: 'caution' },
						helpTitle: 'Pending approvals',
						helpBody: 'Expense reports submitted and waiting for a manager decision.'
					},
					{
						id: 'receipts',
						label: 'Receipts waiting to be matched to an expense report',
						value: formatCountText(locale, 14),
						subtext: 'Waiting for a matching expense report from the owner',
						helpTitle: 'Receipts to review',
						helpBody: 'Receipts uploaded in Claimwick that no expense report references yet.'
					},
					{
						id: 'reimbursed',
						label: 'Reimbursed to employees this month from all departments',
						value: formatAmountText(locale, 12400),
						subtext: 'Paid to 9 employees by bank transfer',
						helpTitle: 'Reimbursed this month',
						helpBody: 'Approved Claimwick expenses already paid back to employees.'
					}
				]
			: [
					{
						id: 'approved',
						label: 'Approved expenses',
						value: formatAmountText(locale, 18920.75),
						subtext: 'Across 3 departments',
						badge: { label: 'Within policy', tone: 'positive' },
						helpTitle: 'Approved expenses',
						helpBody: 'Claimwick expense reports a manager has approved this month.'
					},
					{
						id: 'pending',
						label: 'Pending approvals',
						value: formatCountText(locale, 8),
						subtext: 'Oldest waiting since Monday',
						badge: { label: 'Needs review', tone: 'caution' },
						helpTitle: 'Pending approvals',
						helpBody: 'Expense reports submitted and waiting for a manager decision.'
					},
					{
						id: 'receipts',
						label: 'Receipts to review',
						value: formatCountText(locale, 14),
						subtext: 'Waiting for a matching expense report',
						helpTitle: 'Receipts to review',
						helpBody: 'Receipts uploaded in Claimwick that no expense report references yet.'
					},
					{
						id: 'reimbursed',
						label: 'Reimbursed this month',
						value: formatAmountText(locale, 12400),
						subtext: 'Paid to 9 employees',
						helpTitle: 'Reimbursed this month',
						helpBody: 'Approved Claimwick expenses already paid back to employees.'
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
		<p class="text-xs font-medium text-muted-foreground">Cards variant</p>
		<MetricStrip items={cardItems} density="kpi" variant="cards" />
	</div>
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Meta density</p>
		<MetricStrip items={items.slice(0, 3)} density="meta" />
	</div>
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Badge as the value</p>
		<MetricStrip items={badgeOnlyItems} density="kpi" columns={3} />
	</div>
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Columns: 2</p>
		<MetricStrip items={items.slice(0, 4)} density="kpi" columns={2} />
	</div>
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Columns: 3</p>
		<MetricStrip items={items.slice(0, 3)} density="kpi" columns={3} />
	</div>
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Columns: 4</p>
		<MetricStrip items={items.slice(0, 4)} density="kpi" columns={4} />
	</div>
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">Columns: auto</p>
		<MetricStrip items={items.slice(0, 2)} density="kpi" columns="auto" />
	</div>
</div>
