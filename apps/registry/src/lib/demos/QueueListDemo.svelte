<script lang="ts">
	import QueueList from '#blocks/QueueList.svelte';
	import type { QueueListItem, QueueListSection } from '#blocks/QueueList.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import { untrack } from 'svelte';
	import ReceiptIcon from '@lucide/svelte/icons/receipt';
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
						meta: 'Due Friday',
						amountText: formatAmountText(locale, 1240.5),
						status: { label: 'Pending', tone: 'caution' },
						href: '#queue-quarterly-report'
					},
					{
						id: 'q2',
						kindLabel: 'Request',
						title: 'Budget request',
						subtitle: 'Operations',
						amountText: formatAmountText(locale, 860),
						status: { label: 'Pending', tone: 'caution' },
						actions: [
							{ label: 'Approve', onSelect: () => openItem('Budget request', 'Approved') },
							{ label: 'Return', onSelect: () => openItem('Budget request', 'Returned') },
							{ label: 'Withdraw', destructive: true, onSelect: () => openItem('Budget request', 'Withdrawn') },
							{ label: 'Archive', disabled: true }
						]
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

	function openItem(itemTitle: string, outcome: string): void {
		status = `${outcome} ${itemTitle}.`;
	}

	const sections: QueueListSection[] = $derived([
		{
			id: 'review',
			label: 'Needs review',
			countText: formatCountText(locale, reviewItems.length),
			items: reviewItems.map((item) => ({
				...item,
				actions: item.actions ?? [{ label: 'Open', onSelect: () => openItem(item.title, 'Opened') }]
			})),
			viewAllHref: '#queue-review',
			viewAllLabel: 'See all reviews'
		},
		{
			id: 'done',
			label: 'Completed',
			countText: formatCountText(locale, doneItems.length),
			items: doneItems.map((item) => ({
				...item,
				actions: [{ label: 'Open', onSelect: () => openItem(item.title, 'Opened') }]
			}))
		},
		{
			id: 'waiting',
			label: 'Waiting on others',
			items: [],
			emptyText: 'Nothing is waiting on another team.'
		},
		{
			id: 'loading',
			label: 'Loading',
			items: [],
			loading: true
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

{#snippet receiptIcon()}
	<ReceiptIcon class="size-4" aria-hidden="true" />
{/snippet}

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

	<QueueList title="Work queue" headingLevel={3} {sections} bind:activeSectionId />

	<QueueList
		title="Expense approvals"
		headingLevel={3}
		description="Claimwick expense reports and receipts waiting for a decision."
		headerBadge="Due Friday"
		sectionsLabel="Approval sections"
		sections={[
			{
				id: 'approvals',
				label: 'Waiting for a decision',
				countText: formatCountText(locale, 3),
				items: [
					{
						id: 'c1',
						kindLabel: 'Expense report',
						title: stress
							? 'Office supplies expense report with a very long title that needs wrapping'
							: 'Office supplies expense report',
						subtitle: 'Finance',
						amountText: formatAmountText(locale, 742.18),
						status: { label: 'Pending', tone: 'caution' },
						icon: receiptIcon,
						actionVariant: 'outline',
						actionShowArrow: true,
						actions: [
							{ label: 'Review', onSelect: () => (status = 'Opened the office supplies expense report.') }
						]
					},
					{
						id: 'c2',
						kindLabel: 'Receipt',
						title: stress ? 'Train tickets receipt for the client visit' : 'Train tickets receipt',
						subtitle: 'Operations',
						amountText: formatAmountText(locale, 186.4),
						status: { label: 'Receipt needed', tone: 'destructive' },
						icon: receiptIcon,
						actions: [
							{ label: 'Request', onSelect: () => (status = 'Requested the train tickets receipt.') },
							{ label: 'Delete', destructive: true, onSelect: () => (status = 'Deleted the train tickets receipt.') }
						]
					},
					{
						id: 'c3',
						kindLabel: 'Expense report',
						title: stress ? 'Client dinner expense report with several receipts' : 'Client dinner expense report',
						subtitle: 'Sales',
						amountText: formatAmountText(locale, 324.9),
						status: { label: 'Waiting', tone: 'info' },
						icon: receiptIcon,
						href: '#expense-client-dinner',
						actions: [
							{ label: 'Review', onSelect: () => (status = 'Opened the client dinner expense report.') }
						]
					}
				]
			}
		]}
	/>
</div>
