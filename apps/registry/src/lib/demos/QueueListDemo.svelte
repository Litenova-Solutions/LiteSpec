<script lang="ts">
	import QueueList from '#blocks/QueueList.svelte';
	import type { QueueListItem, QueueListSection } from '#blocks/QueueList.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import { untrack } from 'svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let activeSectionId = $state('review');
	let status = $state('');
	let showFailed = $state(untrack(() => stress));

	// Section counts are the lengths of the rendered item lists, so the
	// count text always matches what is on screen.
	const reviewItems: QueueListItem[] = $derived(
		stress
			? [
					{
						id: 'q1',
						kindLabel: 'Report',
						title: 'Quarterly report with a very long title that needs wrapping',
						subtitle: 'Finance',
						amountText: formatAmountText(locale, 1240.5),
						status: { label: 'Pending', tone: 'caution' }
					},
					{
						id: 'q2',
						kindLabel: 'Request',
						title: 'Budget request for new equipment',
						subtitle: 'Operations',
						amountText: formatAmountText(locale, 1899.99),
						status: { label: 'Pending', tone: 'caution' }
					},
					{
						id: 'q3',
						kindLabel: 'Document',
						title: 'Contract draft',
						subtitle: 'Legal',
						status: { label: 'Waiting', tone: 'info' }
					},
					{
						id: 'q4',
						kindLabel: 'Report',
						title: 'Monthly summary',
						subtitle: 'Finance',
						amountText: formatAmountText(locale, 612.4),
						status: { label: 'Pending', tone: 'caution' }
					},
					{
						id: 'q5',
						kindLabel: 'Request',
						title: 'Travel reimbursement',
						subtitle: 'Operations',
						amountText: formatAmountText(locale, 432.99),
						status: { label: 'Pending', tone: 'caution' }
					},
					{
						id: 'q6',
						kindLabel: 'Document',
						title: 'Supplier agreement',
						subtitle: 'Legal',
						status: { label: 'Waiting', tone: 'info' }
					}
				]
			: [
					{
						id: 'q1',
						kindLabel: 'Report',
						title: 'Quarterly report',
						subtitle: 'Finance',
						amountText: formatAmountText(locale, 1240.5),
						status: { label: 'Pending', tone: 'caution' }
					},
					{
						id: 'q2',
						kindLabel: 'Request',
						title: 'Budget request',
						subtitle: 'Operations',
						amountText: formatAmountText(locale, 860),
						status: { label: 'Pending', tone: 'caution' }
					},
					{
						id: 'q3',
						kindLabel: 'Document',
						title: 'Contract draft',
						subtitle: 'Legal',
						status: { label: 'Waiting', tone: 'info' }
					}
				]
	);

	const doneItems: QueueListItem[] = $derived([
		{
			id: 'd1',
			kindLabel: 'Report',
			title: 'Monthly summary',
			subtitle: 'Finance',
			status: { label: 'Approved', tone: 'positive' }
		},
		{
			id: 'd2',
			kindLabel: 'Request',
			title: 'Travel reimbursement',
			subtitle: 'Operations',
			amountText: formatAmountText(locale, 612.4),
			status: { label: 'Approved', tone: 'positive' }
		}
	]);

	function openItem(item: QueueListItem): void {
		status = `Opened ${item.title}.`;
	}

	const sections: QueueListSection[] = $derived([
		{
			id: 'review',
			label: 'Needs review',
			countText: formatCountText(locale, reviewItems.length),
			items: reviewItems.map((item) => ({
				...item,
				actions: [{ label: 'Open', onSelect: () => openItem(item) }]
			}))
		},
		{
			id: 'done',
			label: 'Completed',
			countText: formatCountText(locale, doneItems.length),
			items: doneItems.map((item) => ({
				...item,
				actions: [{ label: 'Open', onSelect: () => openItem(item) }]
			}))
		},
		...(showFailed
			? [
					{
						id: 'failed',
						label: 'Failed to load',
						items: [],
						error: 'This section could not be loaded.',
						onRetry: () => {
							showFailed = false;
							status = 'The failed section loaded successfully.';
						},
						retryLabel: 'Try again'
					} satisfies QueueListSection
				]
			: [])
	]);
</script>

<div class="space-y-3">
	<div class="flex flex-wrap items-center gap-3">
		{#if status !== ''}
			<p class="text-sm text-muted-foreground" aria-live="polite">{status}</p>
		{/if}
		{#if stress && !showFailed}
			<Button
				variant="outline"
				size="sm"
				onclick={() => {
					showFailed = true;
					status = '';
					activeSectionId = 'failed';
				}}
			>
				Show failed section again
			</Button>
		{/if}
	</div>

	<QueueList title="Work queue" headingLevel={3} {sections} layout="tabbed" bind:activeSectionId />
</div>
